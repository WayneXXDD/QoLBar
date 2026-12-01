using System;

namespace QoLBar;

// Instruction validation is independent of game memory so it can be checked in CI.
internal static class MacroLinePatchPlan
{
    internal static readonly string[] CopySignatures =
    [
        "48 8D 73 70 BB ?? 00 00 00", // 7.58: lea rsi,[rbx+70h]; mov ebx,15
        "48 8D 77 70 BF ?? 00 00 00", // Earlier: lea rsi,[rdi+70h]; mov edi,15
    ];
    internal const string ExecuteSignature = "41 83 F8 ?? 0F 8D ?? ?? ?? ?? 49 6B C8 68";
    internal const int CopyImmediateOffset = 5;
    internal const int ExecuteImmediateOffset = 3;

    internal static bool IsUnmodifiedGameCode(ReadOnlySpan<byte> copy, ReadOnlySpan<byte> execute)
    {
        if (copy.Length < 9 || execute.Length < 14) return false;
        if (copy[0] != 0x48 || copy[1] != 0x8D || copy[3] != 0x70) return false;
        if (!((copy[2] == 0x73 && copy[4] == 0xBB) ||
              (copy[2] == 0x77 && copy[4] == 0xBF))) return false;
        if (copy[CopyImmediateOffset] != 15 || copy[6] != 0 || copy[7] != 0 || copy[8] != 0) return false;
        return execute[0] == 0x41 && execute[1] == 0x83 && execute[2] == 0xF8 &&
               execute[ExecuteImmediateOffset] == 15 &&
               execute[4] == 0x0F && execute[5] == 0x8D &&
               execute[10] == 0x49 && execute[11] == 0x6B &&
               execute[12] == 0xC8 && execute[13] == 0x68;
    }

    internal static bool IsSupportedLineCount(int count) => count is >= 15 and <= 30;
    internal static bool CanRun(int count, bool patchesAvailable) =>
        IsSupportedLineCount(count) && (count == 15 || patchesAvailable);
}
