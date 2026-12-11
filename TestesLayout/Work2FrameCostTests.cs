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

    internal static void VerifyReflowStamp(Action<bool, string> check)
    {
        var stamp = new LayoutReflowStamp<(long Revision,int Width,int Height,int Dpi,bool OwnScroll),
            (int EditorWidth,int EditorHeight,bool ScrollVisible,int Maximum)>();
        var key = (0L,320,140,120,true);
        var geometry = (308,140,true,65);
        int layouts = 0;
        void Reflow((long,int,int,int,bool) next, (int,int,bool,int) actual)
        {
            if (stamp.Matches(next, actual)) return;
            stamp.Invalidate();
            layouts++;
            stamp.Commit(next, actual);
        }
        check(!stamp.Matches(key,geometry), "Sem medição inicial não há reutilização");
        for (int frame = 0; frame < 600; frame++)
        {
            Reflow(key,geometry);
            check(stamp.Matches(key,geometry) && layouts == 1, "Geometria estável não repete layout");
        }
        foreach (var changed in new[] { (1L,320,140,120,true), (1L,321,140,120,true),
            (1L,321,141,120,true), (1L,321,141,144,true), (1L,321,141,144,false) })
        {
            check(!stamp.Matches(changed,geometry), "Mudança real exige reconciliação");
            Reflow(changed,geometry);
            check(stamp.Matches(changed,geometry), "Somente geometria reconciliada pode ser reutilizada");
            key=changed;
        }
        var drift = (320,140,false,0);
        check(!stamp.Matches(key,drift), "Alteração externa dos bounds invalida reuso");
        Reflow(key,drift);
        check(stamp.Matches(key,drift) && !stamp.Matches(key,geometry), "Não confundir geometria antiga com atual");
        stamp.Invalidate();
        check(!stamp.Matches(key,drift), "Falha após invalidar não publica resultado parcial");
        Reflow(key,drift);
        check(stamp.Matches(key,drift) && layouts==8, "Recuperação após falha exige novo layout");
    }

}
