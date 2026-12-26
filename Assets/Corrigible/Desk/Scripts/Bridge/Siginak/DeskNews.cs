using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Panonun bir kerelik haberi (ilk saatler planı, aşama 4): ilk iz belgesinden sonra panoda izi olan kişi. İş değildir: oyuncu panoya gelince
    /// birkaç saniye yanar ve biter. Kayda yazılmaz; yüklenen oyunda o ana dek olmuş sayılır. YZ ALARMI ile İFŞA'nın haberi örtülerinin inişidir
    /// (<see cref="SiginakGauges"/>, SonSalter_IlkSaatler PROMPT §8).
    /// </summary>
    public sealed class DeskNews
    {
        Simulation of;
        bool traced;

        public bool Person { get; private set; }

        public void Reset() { of = null; Person = false; }

        /// <summary>Durum değişince çağrılır.</summary>
        public void Observe(Simulation sim)
        {
            if (sim == null) { Reset(); return; }
            bool trace = DeskJobFinder.Traced(sim) != null;
            if (sim != of) { Reset(); of = sim; traced = false; }
            else if (!trace) Person = false;
            else if (!traced) Person = true;
            traced |= trace;
        }

        /// <summary>Bakışa düşen haber; yoksa <see cref="CueSpot.None"/>.</summary>
        public CueSpot Spot(SiginakPose pose) => pose == SiginakPose.Shelf && Person ? CueSpot.TracedPerson : CueSpot.None;

        public void Seen(CueSpot spot) { if (spot == CueSpot.TracedPerson) Person = false; }
    }
}
