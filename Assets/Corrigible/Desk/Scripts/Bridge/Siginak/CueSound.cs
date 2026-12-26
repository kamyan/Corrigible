using Corrigible.Game.Audio;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// İşaretlerin sesi (ilk saatler planı, aşama 5): kımıldayan nesne kendi sesini çıkarır. Kliplerin düzeyleri birbirinden çok ayrıdır (en kısığı en
    /// yükseğinden 30 kat zayıf), bu yüzden her sesin kendi çarpanı vardır (<c>deskCue.sound.*</c>, baskında <c>hud.ek5.cue.sound.*</c>): hepsi müziğin
    /// üstünde, birbirine yakın ve kısık duyulur (<c>CueSoundTests</c>).
    /// </summary>
    public static class CueSound
    {
        public const string Room = "deskCue.sound.", Raid = "hud.ek5.cue.sound.";

        /// <summary>Odadaki nesnenin sesi ve çarpanının adı; sesi yoksa null.</summary>
        public static (Cue cue, string key)? Of(CueSpot spot)
        {
            switch (spot)
            {
                case CueSpot.Region:
                case CueSpot.Candidates: return (Cue.PinDrop, "pin");
                case CueSpot.SlipAction:
                case CueSpot.SquadAction:
                case CueSpot.FrontAction:
                case CueSpot.PaperRows:
                case CueSpot.PaperConfirm:
                case CueSpot.Book:
                case CueSpot.Recipe: return (Cue.BoardBookOpen, "paper");
                case CueSpot.ShelterKey:
                case CueSpot.DeskKey:
                case CueSpot.DoorKey:
                case CueSpot.DrawerSwitch: return (Cue.SwitchClack, "key");
                case CueSpot.Cover:
                case CueSpot.Lever: return (Cue.BoardFlap, "cover");
                case CueSpot.Evrak:
                case CueSpot.Receipt: return (Cue.SlipPrint, "receipt");
                case CueSpot.Order:
                case CueSpot.Crew:
                case CueSpot.BackPlate:
                case CueSpot.ArmorSlot:
                case CueSpot.Material:
                case CueSpot.Plate:
                case CueSpot.WatchPocket:
                case CueSpot.DevelopSlot:
                case CueSpot.TracedPerson: return (Cue.BoardReturn, "board");
                case CueSpot.Drawer: return (Cue.AdmissionDrawer, "drawer");
                default: return null;
            }
        }

        /// <summary>Baskında: kişi (taş), eşya (kasa, sunucu, istasyon), karttaki satır, EMRİ İLET.</summary>
        public static readonly (Cue cue, string key) Figure = (Cue.PinDrop, "figure"), Thing = (Cue.BoardPadlock, "thing"), Row = (Cue.BoardFlap, "row"), End = (Cue.SwitchClack, "end");

        /// <param name="pan">Nesnenin ekrandaki yeri (<see cref="Sfx.PanOf"/>): ses onun yanından gelir.</param>
        public static void Play(CueSpot spot, SiginakTheme theme, float pan = 0)
        {
            if (Of(spot) is var (cue, key) && theme != null) Sfx.Play(cue, theme.NumberOf(Room + key, 0.5f), pan);
        }

        public static void Play((Cue cue, string key) sound, RaidTheme theme, float pan = 0)
        {
            if (theme != null) Sfx.Play(sound.cue, theme.Number(Raid + sound.key, 0.5f), pan);
        }
    }
}
