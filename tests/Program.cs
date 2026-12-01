using System;
using QoLBar;

var current = Convert.FromHexString("488D7370BB0F000000");
var legacy = Convert.FromHexString("488D7770BF0F000000");
var execute = Convert.FromHexString("4183F80F0F8D09040000496BC868");
int checks = 0;
void Check(bool condition, string name)
{
    checks++;
    if (!condition) throw new Exception(name);
}
Check(MacroLinePatchPlan.IsUnmodifiedGameCode(current, execute), "Current 7.58 macro copy/execution loops");
Check(MacroLinePatchPlan.IsUnmodifiedGameCode(legacy, execute), "Previous compiler register allocation");
Check(current[MacroLinePatchPlan.CopyImmediateOffset] == 15 &&
      execute[MacroLinePatchPlan.ExecuteImmediateOffset] == 15, "Offsets point to instruction operands");
for (int i = 0; i < current.Length; i++)
{
    var changed = (byte[])current.Clone(); changed[i] ^= 1;
    Check(!MacroLinePatchPlan.IsUnmodifiedGameCode(changed, execute), $"Changed copy operand/opcode at {i} is rejected");
}
foreach (int i in new[] { 0, 1, 2, 3, 4, 5, 10, 11, 12, 13 })
{
    var changed = (byte[])execute.Clone(); changed[i] ^= 1;
    Check(!MacroLinePatchPlan.IsUnmodifiedGameCode(current, changed), $"Changed execution instruction at {i} is rejected");
}
for (int n = 0; n < current.Length; n++)
    Check(!MacroLinePatchPlan.IsUnmodifiedGameCode(current.AsSpan(0, n), execute), "Short copy instruction");
for (int n = 0; n < execute.Length; n++)
    Check(!MacroLinePatchPlan.IsUnmodifiedGameCode(current, execute.AsSpan(0, n)), "Short execution instruction");
var foreignPatch = (byte[])current.Clone(); foreignPatch[5] = 30;
Check(!MacroLinePatchPlan.IsUnmodifiedGameCode(foreignPatch, execute), "Existing foreign macro patch is not overwritten");
for (int count = 0; count <= 40; count++)
{
    Check(MacroLinePatchPlan.CanRun(count, false) == (count == 15), "Fallback permits only native macros");
    Check(MacroLinePatchPlan.CanRun(count, true) == (count >= 15 && count <= 30), "Extended macro bounds");
}
Console.WriteLine($"Passed {checks} macro compatibility and fallback checks.");
