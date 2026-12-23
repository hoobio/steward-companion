namespace Steward.Core;

internal sealed class FileRetry(TimeSpan budget, Action<TimeSpan>? pause = null)
{
    private const int NotSameDevice = unchecked((int)0x80070011);
    private const int DiskFull = unchecked((int)0x80070070);
    private const int HandleDiskFull = unchecked((int)0x80070027);
    private const int UnixNoSpace = 28;

    public static readonly TimeSpan ShortBudget = TimeSpan.FromMilliseconds(750);

    public static readonly TimeSpan InstallBudget = TimeSpan.FromSeconds(4);

    private static readonly TimeSpan[] Backoff =
        [TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(400)];

    private readonly Action<TimeSpan> _pause = pause ?? Thread.Sleep;
    private TimeSpan _left = budget;

    public static FileRetry Short() => new(ShortBudget);

    public FileRetry Renewed() => new(InstallBudget, _pause);

    public static bool IsFileError(Exception ex) => ex is IOException or UnauthorizedAccessException;

    public void Run(Action action)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (MayClear(ex) && TryWait(attempt))
            {
            }
        }
    }

    public IReadOnlyList<string> RunAll(IEnumerable<string> items, Func<string, bool> attempt)
    {
        List<string> left = [.. items];
        for (var round = 0; ; round++)
        {
            left = [.. left.Where(item => !attempt(item))];
            if (left.Count == 0 || !TryWait(round))
            {
                return left;
            }
        }
    }

    public void Replace(string target, byte[] contents)
    {
        var temp = target + ".tmp";
        var staged = false;
        try
        {
            Run(() =>
            {
                staged = false;
                ClearReadOnly(temp);
                File.WriteAllBytes(temp, contents);
                staged = true;
                ClearReadOnly(target);
                File.Move(temp, target, overwrite: true);
            });
        }
        catch (Exception ex) when (staged && IsFileError(ex) && !IsDiskFull(ex) && File.Exists(target) && !IsReparsePoint(target))
        {
            File.WriteAllBytes(target, contents);
        }
        finally
        {
            TryDelete(temp);
        }
    }

    public static bool TryDelete(string file)
    {
        try
        {
            ClearReadOnly(file);
            File.Delete(file);
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            return false;
        }
    }

    public static void ClearReadOnly(string file)
    {
        if (File.Exists(file)
            && File.GetAttributes(file) is var attributes
            && attributes.HasFlag(FileAttributes.ReadOnly)
            && !attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
        }
    }

    public static bool IsReparsePoint(string path) => File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);

    private static bool MayClear(Exception ex) =>
        IsFileError(ex)
        && ex is not (DirectoryNotFoundException or FileNotFoundException or PathTooLongException)
        && ex.HResult != NotSameDevice
        && !IsDiskFull(ex);

    internal static bool IsDiskFull(Exception ex) => ex.HResult is DiskFull or HandleDiskFull or UnixNoSpace;

    private bool TryWait(int attempt)
    {
        if (attempt >= Backoff.Length || Backoff[attempt] > _left)
        {
            return false;
        }

        _left -= Backoff[attempt];
        _pause(Backoff[attempt]);
        return true;
    }
}
