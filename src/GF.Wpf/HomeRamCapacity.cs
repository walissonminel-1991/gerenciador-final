namespace GerenciadorAplicativos;

internal readonly record struct RamCapacityDisplay(string Text,string Detail);
internal static class HomeRamCapacity
{
    const ulong GiB=1073741824;
    internal static RamCapacityDisplay? Project(ulong? usable,bool complete,IReadOnlyList<ulong?> modules)
    {
        string Format(ulong bytes)=>$"{bytes/(double)GiB:0.#}";
        if(complete&&modules.Count is >0 and <=128&&modules.All(m=>m.HasValue&&m.Value>0))
        {
            ulong sum=0;
            foreach(var module in modules){ulong value=module!.Value;if(ulong.MaxValue-sum<value)return Fallback();sum+=value;}
            if(usable is >0&&usable.Value>sum)return Fallback();
            string display=$"{Format(sum)} GiB";
            bool uniform=modules.All(m=>m==modules[0]);
            if(uniform)display+=$" · {modules.Count}×{Format(modules[0]!.Value)}";
            else display+=$" · {modules.Count} pentes";
            string groups=string.Join(" + ",modules.GroupBy(m=>m!.Value).OrderBy(g=>g.Key).Select(g=>$"{g.Count()}×{Format(g.Key)} GiB"));
            return new(display,$"Memória instalada: {Format(sum)} GiB ({groups}); "+(usable is >0?$"utilizável pelo Windows: {Format(usable.Value)} GiB.":"capacidade utilizável ainda não confirmada."));
        }
        return Fallback();
        RamCapacityDisplay? Fallback()=>usable is >0?new RamCapacityDisplay($"{usable.Value/(double)GiB:F1} GiB","Capacidade utilizável informada pelo Windows; composição física não confirmada."):null;
    }
}
