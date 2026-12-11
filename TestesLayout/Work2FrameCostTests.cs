using GerenciadorAplicativos;

internal static class Work2FrameCostTests
{
    internal static void Run(Action<bool, string> check)
    {
        var cache=new LayoutMeasurementCache<(string Text,int Font,int Dpi,int Width,int Flags),int>(64);
        int measured=0;
        int Measure((string Text,int Font,int Dpi,int Width,int Flags) key)
        {
            measured++;
            return key.Text.Length*key.Font+key.Dpi+key.Width+key.Flags;
        }
        var keys=new[] { ("Texto",9,120,640,1), ("Texto",9,120,628,1),
            ("Outro",9,120,628,1), ("Texto",10,120,628,1), ("Texto",9,144,628,1), ("Texto",9,120,628,2) };
        for(int frame=0;frame<100;frame++)
        foreach(var key in keys)
            check(cache.GetOrMeasure(key,Measure)==key.Item1.Length*key.Item2+key.Item3+key.Item4+key.Item5,
                "Medidas alternadas preservam resultado de cada chave");
        check(measured==keys.Length && cache.Count==keys.Length,"600 solicitações exigem somente seis medidas distintas");
        var bounded=new LayoutMeasurementCache<int,int>(4);
        int calls=0;
        int Compute(int n){calls++;return n*3;}
        for(int i=0;i<20;i++)check(bounded.GetOrMeasure(i,Compute)==i*3 && bounded.Count<=4,"Cache limitado com dados dinâmicos");
        check(calls==20,"Nenhuma leitura inédita omitida");
        try{bounded.GetOrMeasure(21,_=>throw new InvalidOperationException("synthetic"));}
        catch(InvalidOperationException ex) when(ex.Message=="synthetic"){}
        check(bounded.Count==4 && bounded.GetOrMeasure(19,Compute)==57 && calls==20,"Falha não descarta resultados válidos");
        check(bounded.GetOrMeasure(21,Compute)==63 && calls==21 && bounded.Count==1,"Falha não deixa valor falso; próximo miss recupera");
        check(bounded.GetOrMeasure(0,Compute)==0 && calls==22,"Evicção não retorna medida obsoleta");
    }
}
