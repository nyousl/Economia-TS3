using Sims3.SimIFace;

// O jogo (TuningControl.TuneAssemblies) so examina assemblies marcados com [Tunable].
[assembly: Tunable]

namespace Economia
{
    /// <summary>
    /// Via de entrada "Instantiator" (padrao dos mods NRaas). O pacote traz um XML de tuning cujo nome e
    /// "Economia.EconomiaStartup" com kInstantiator=True; ao aplicar esse valor, o jogo acessa o campo
    /// estatico e o Mono executa o construtor estatico abaixo.
    /// </summary>
    public class EconomiaStartup
    {
        [Tunable]
        protected static bool kInstantiator = false;

        static EconomiaStartup()
        {
            Bootstrap.Start("Tuning (kInstantiator)");
        }
    }
}
