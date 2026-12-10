using GerenciadorAplicativos;

internal static class Work2LayoutPolicyTests
{
    internal static void VerifyAdaptiveToolbarBudget(Action<bool, string> Check)
    {
        // Exercita os limites exatos em unidades físicas, sem depender de monitor.
        foreach (int scale in new[] { 1, 2, 3 })
        foreach (bool details in new[] { false, true })
        {
            int v=115*scale, s=140*scale, o=170*scale, d=82*scale;
            int threshold=v+s+o+(details?d:0);
            for(int width=1;width<=threshold+100*scale;width++)
            {
                var p=V269AdaptiveToolbar.Measure(width,v,s,o,d,207*scale,details);
                if(p.Mode==V269AdaptiveToolbar.Mode.Inline)
                    Check(p.Verify>=v && p.Sort>=o && width-p.Verify-p.Sort-p.Details>=s,
                        "toolbar inline preserva as larguras mínimas");
                else if(p.Mode==V269AdaptiveToolbar.Mode.Overflow)
                    Check(p.SortInMenu && p.More>0 && p.Rows==1 &&
                        width-p.Verify-p.Details-p.More>=s,
                        "Priority+ mantém busca, consulta e detalhes, sem cortar o menu");
                else if(p.Mode==V269AdaptiveToolbar.Mode.TwoRows)
                    Check(!p.SortInMenu && width-p.Verify>=Math.Max(s,o) && p.Rows==2,
                        "toolbar em duas linhas preserva os filtros");
                else Check(p.Rows==(details?4:3) && p.SortInMenu==(width<o),
                    "toolbar estreita conserva todos os comandos");
            }
            Check(V269AdaptiveToolbar.Measure(threshold,v,s,o,d,207*scale,details).Mode==
                V269AdaptiveToolbar.Mode.Inline,"transição inline no limite exato");
            Check(V269AdaptiveToolbar.Measure(threshold-1,v,s,o,d,207*scale,details).Mode!=
                V269AdaptiveToolbar.Mode.Inline,"transição antes do corte");
        }
    }

    internal static void VerifyNavigationViewportBudget(Action<bool, string> Check)
    {
        for (int available = 1; available <= 800; available++)
        foreach (int minimum in new[] { 30, 44, 65 })
        {
            const int fixedHeight = 42, count = 8;
            int requested = Math.Min(58, Math.Max(20, (available - fixedHeight) / count));
            var plan = V269LayoutPolicy.NavigationViewport(available, fixedHeight, count, requested, minimum);
            Check(plan.RowHeight >= minimum && plan.RowHeight >= requested &&
                plan.RequiredHeight == fixedHeight + count * plan.RowHeight &&
                plan.Scroll == (plan.RequiredHeight > available),
                "navegação preserva o piso dimensional antes de acionar rolagem");
        }
    }
}
