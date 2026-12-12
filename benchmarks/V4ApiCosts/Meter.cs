using System.Diagnostics;
using System.Runtime.CompilerServices;

internal static class Meter
{
    private static readonly int[] Input = Enumerable.Range(0, 1024).ToArray();
    private const int ReferenceResult = 1265336849;
    private static int referenceCount;
    private static readonly List<Action> Retries = [];
    private static int cases;
    private static int regressions;

    // 1 unit は 0〜1023 の int 配列に対する次のハッシュ計算 1 回の所要時間の 1/1024。
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Reference()
    {
        int hash = 17;
        foreach (int value in Input)
            hash = unchecked(hash * 31 + value);
        return hash;
    }

    internal static void Start()
    {
        cases = regressions = 0;
        Retries.Clear();
        referenceCount = WarmUp("reference", Reference, ReferenceResult);
        Console.WriteLine("| name | size | ns | units | maxUnits | bytes | maxBytes | review |");
        Console.WriteLine("|---|---:|---:|---:|---:|---:|---:|---|");
    }

    internal static void Check(string name, int size, Func<int> action, int expected, long maxBytes, long maxUnits)
    {
        int count = WarmUp(name, action, expected);
        var sample = Measure(action, count, expected);
        if (sample.Units <= maxUnits)
        {
            Report(name, size, maxBytes, maxUnits, sample);
            return;
        }

        // Leave time between measurements so that one busy interval does not
        // affect both. Recalibrate the batch and retain either allocation overrun.
        Retries.Add(() =>
        {
            var retry = Measure(action, WarmUp(name, action, expected), expected);
            var best = retry.Units < sample.Units ? retry : sample;
            best.Bytes = Math.Max(sample.Bytes, retry.Bytes);
            Report(name, size, maxBytes, maxUnits, best);
        });
    }

    private static void Report(string name, int size, long maxBytes, long maxUnits,
        (double Ns, long Units, long Bytes) sample)
    {
        string review = Review(sample.Units, maxUnits, sample.Bytes, maxBytes);
        Console.WriteLine(FormattableString.Invariant(
            $"| {name} | {size} | {sample.Ns:F3} | {sample.Units} | {maxUnits} | {sample.Bytes} | {maxBytes} | {review} |"));
        cases++;
        if (review != "OK")
        {
            regressions++;
            Console.Error.WriteLine($"::warning::{name} (N={size}) が上限を超えました ({review})");
        }
    }

    private static int WarmUp(string name, Func<int> action, int expected)
    {
        int result = action();
        if (result != expected)
            throw new InvalidOperationException($"{name} の期待値は {expected}、実測値は {result} です。");

        int count = 1;
        // A single GC pause during calibration must not select a tiny batch.
        long minimum = Stopwatch.Frequency / 1000;
        while (count < 1 << 20)
        {
            if (Batch(action, count, expected).Ticks >= minimum &&
                Batch(action, count, expected).Ticks >= minimum) break;
            count *= 2;
        }
        return count;
    }

    private static (long Ticks, long Bytes) Batch(Func<int> action, int count, int expected)
    {
        int checksum = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < count; i++)
            checksum = unchecked(checksum + action());
        long ticks = Stopwatch.GetTimestamp() - start;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        if (checksum != unchecked(expected * count))
            throw new InvalidOperationException("測定中に結果が変わりました。");
        return (ticks, bytes);
    }

    private static (double Ns, long Units, long Bytes) Measure(Func<int> action, int count, int expected)
    {
        // 各回の直前に同じスレッドで基準を測る。各指標の中央値を取り、上限判定用の値は切り上げる。
        const int rounds = 5;
        Span<double> ns = stackalloc double[rounds];
        Span<double> units = stackalloc double[rounds];
        Span<double> bytes = stackalloc double[rounds];
        for (int i = 0; i < rounds; i++)
        {
            double ticksPerStep = Batch(Reference, referenceCount, ReferenceResult).Ticks / (double)referenceCount / Input.Length;
            var batch = Batch(action, count, expected);
            double ticksPerCall = batch.Ticks / (double)count;
            ns[i] = ticksPerCall * 1e9 / Stopwatch.Frequency;
            units[i] = ticksPerCall / ticksPerStep;
            bytes[i] = batch.Bytes / (double)count;
        }
        ns.Sort();
        units.Sort();
        bytes.Sort();
        const int middle = rounds / 2;
        return (ns[middle], checked((long)Math.Ceiling(units[middle])), (long)Math.Ceiling(bytes[middle]));
    }

    private static string Review(long units, long maxUnits, long bytes, long maxBytes) =>
        (units > maxUnits, bytes > maxBytes) switch
        {
            (true, true) => "time+bytes",
            (true, false) => "time",
            (false, true) => "bytes",
            (false, false) => "OK"
        };

    private static int ExitCode(bool strict, int failures) => strict && failures > 0 ? 1 : 0;

    internal static int Finish(bool strict)
    {
        foreach (var retry in Retries) retry();
        Console.WriteLine();
        Console.WriteLine($"{cases} 件中 {regressions} 件が上限を超えました。");
        return ExitCode(strict, regressions);
    }

    internal static void SelfTest()
    {
        if (Batch(() => { GC.KeepAlive(new byte[2048]); return 1; }, 2, 1).Bytes < 4096)
            throw new InvalidOperationException("割り当ての計測に失敗しました。");
        // 実時間に依存せず、上限と同値、各指標の単独超過、同時超過、終了コードを検証する。
        if (Review(10, 10, 0, 0) != "OK" || Review(11, 10, 0, 0) != "time" ||
            Review(9, 10, 1, 0) != "bytes" || Review(11, 10, 21, 20) != "time+bytes" ||
            ExitCode(false, 1) != 0 || ExitCode(true, 0) != 0 || ExitCode(true, 1) != 1)
            throw new InvalidOperationException("上限判定または終了コードの自己テストに失敗しました。");
    }
}
