int checks = 0;
void Check(bool condition, string reason)
{
    if (!condition) throw new InvalidOperationException(reason);
    checks++;
}
Work2LayoutPolicyTests.VerifyAdaptiveToolbarBudget(Check);
Work2LayoutPolicyTests.VerifyNavigationViewportBudget(Check);
Console.WriteLine($"PASS WORK2_LAYOUT_POLICY checks={checks}");
