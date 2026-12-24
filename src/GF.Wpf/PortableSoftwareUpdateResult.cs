namespace GerenciadorAplicativos;
internal static class PortableSoftwareUpdateResult
{
    internal static string Describe(WinUpdateChoice offer,WindowsUpdateOperation result)
    {
        string? identity=WindowsUpdateSearchPolicy.CanonicalSelectedIdentity(offer.Id);
        bool phaseResult=result.Outcome is WindowsUpdateOutcome.Download or WindowsUpdateOutcome.Installation;
        bool coherent=identity!=null&&Enum.IsDefined(result.Outcome)&&
            (phaseResult ? result.Items.Count==1||result.Items.Count==0&&result.Overall.Code==-1
                         : result.Items.Count==0);
        var lines=new List<string>();
        if(!coherent)
        {
            lines.Add("Resultado inconclusivo: o retorno não corresponde à revisão selecionada. Consulte o Windows Update antes de repetir.");
            if(result.Outcome==WindowsUpdateOutcome.Download)lines.Add("Retorno indica etapa de download, não uma instalação.");
            lines.Add($"Código global recebido: {result.Overall.Code} (HRESULT 0x{result.Overall.Error:X8}).");
        }
        else lines.Add(result.Summary);
        lines.Add($"Oferta revisada: {offer.Title} • {offer.Kb} • {identity??"Identidade não confirmada"}");
        if(coherent)
        {
            string Format(WindowsUpdateNativeResult native)=>native.Description+
                $" • código {native.Code} • HRESULT "+(native.Error==0?"0x00000000":WindowsUpdateOperation.ErrorText(native.Error).Trim());
            if(phaseResult)
            {
                lines.Add("Etapa do retorno: "+(result.Outcome==WindowsUpdateOutcome.Download?"Download (sem instalação)":"Instalação"));
                lines.Add("Resultado global: "+Format(result.Overall));
                lines.Add(result.Items.Count==1?"Resultado da revisão selecionada: "+Format(result.Items[0]):
                    "Resultado individual não recebido.");
            }
            else if(result.Overall.Error!=0)lines.Add("Retorno nativo: "+Format(result.Overall));
        }
        // A true value anywhere is a positive native indication of restart.
        // Absence is known only for a coherent installation with both flags false.
        if(result.RequiresRestart)
            lines.Add(coherent?"Reinício necessário. O GF não reinicia automaticamente.":"Retorno inconsistente indica necessidade de reinício; confirme no Windows Update. O GF não reinicia automaticamente.");
        else if(coherent&&result.Outcome==WindowsUpdateOutcome.Installation&&result.Items.Count==1&&
            result.Overall.RebootRequired==false&&result.Items[0].RebootRequired==false)
            lines.Add("Reinício não solicitado pelo Windows neste retorno.");
        else lines.Add("Necessidade de reinício não confirmada.");
        return string.Join("\n",lines);
    }
}