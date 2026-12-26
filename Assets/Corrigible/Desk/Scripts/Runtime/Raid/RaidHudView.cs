using Corrigible.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Corrigible.Desk
{
    /// <summary>
    /// Baskın HUD'u (SonSalter_BaskinYenileme): düz koyu paneller. Üst kenarda evrenin ışığı (<see cref="RaidPhaseLineView"/>), evre değişince ortadan
    /// geçen bant (<see cref="RaidPhaseBandView"/>). Sol üstte TUR paneli (<see cref="RaidTurnPanelView"/>, Ek5-E3) ve altında
    /// telsiz istasyonları (<see cref="RaidStationPanelView"/>), sağ üstte TELSİZ, KURALLAR, GERİ ÇEKİL ve SIRA
    /// (<see cref="RaidTopButtonsView"/>, Ek5-E4), sol altta seçili kişinin kartı (<see cref="RaidPersonCardView"/>, Ek5-E5a) ya da saha günlüğü
    /// (<see cref="RaidFieldLogView"/>, Ek5-E9), sağ altta üstüne gelinen
    /// karenin kartı (<see cref="RaidInspectCardView"/>, Ek5-E6a) ve onun altında Geri al ile EMRİ İLET (<see cref="RaidCommandView"/>, Ek5-E7); onaylar
    /// (<see cref="RaidConfirmPanelView"/>, Ek5-E10) bastıran düğmenin yanında. Üst ortada geçici olay şeridi (<see cref="RaidEventStripView"/>, Ek5-E11).
    /// Baskın bitince sonuç kartı (<see cref="RaidResultCardView"/>, Ek5-E12b).
    /// Tahta kurallarını hesaplamaz; veri kaynağı ve komut sınırına bağlanır. Yerleşim prefab'da (yuvalar hazır).
    /// <para>Ek 5 (Ek5-B6b; PROMPT_rev6_ek5.md §3.7 Kalkanlar): görev formu, konum kartı (antet), kilitli kâğıt, telsiz masası ve durum
    /// kartı kalktı; ekip kartlarının şeridi ve yetenek kartı da (Ek5-E5a). Verileri <see cref="RaidViewModel"/>'de durur.</para>
    /// </summary>
    public sealed class RaidHudView : MonoBehaviour
    {
        [SerializeField] MonoBehaviour dataSource, commandSource;
        [SerializeField] RaidPanelsView panels;
        public RaidPanelsView Panels => panels;
        [Tooltip("Sonuç kartı (RaidPanels.prefab): baskın bitene dek kapalı.")]
        [SerializeField] RaidResultCardView resultCard;
        public RaidResultCardView ResultCard => resultCard;
        [Tooltip("Alt ortadaki telsiz kutusu (RadioCaption.prefab; SonSalter_TelsizKonusmalari): köşelerin grubunda değildir, tıklamayı geçirir.")]
        [SerializeField] RadioCaptionView radio;
        public RadioCaptionView Radio => radio;
        [SerializeField] CanvasGroup cornerGroup;
        [Tooltip("TUR paneli: baskın bitince de açık kalır, köşelerin grubunda değildir.")]
        [SerializeField] RaidTurnPanelView turnPanel;
        [Tooltip("TUR panelinin altında korunan üç telsiz istasyonu: baskın bitince de görünür.")]
        [SerializeField] RaidStationPanelView stationPanel;
        [Tooltip("Sağ üst düğmeler: baskın bitince de görünür, köşelerin grubunda değildir.")]
        [SerializeField] RaidTopButtonsView topButtons;
        [Tooltip("Sağ altta Geri al ve EMRİ İLET, makine evresinde paneli; baskın bitince kapalı.")]
        [SerializeField] RaidCommandView command;
        [Tooltip("Ekranın üst kenarında evrenin ışığı.")]
        [SerializeField] RaidPhaseLineView phaseLine;
        [Tooltip("Evre değişince ortadan geçen bant; ışın tutmaz.")]
        [SerializeField] RaidPhaseBandView phaseBand;
        public RaidPhaseBandView PhaseBand => phaseBand;
        [Header("Kartlar")]
        [Tooltip("Sol altta seçili kişinin kartı; kimse seçili değilken kapalı.")]
        [SerializeField] RaidPersonCardView personCard;
        [Tooltip("Kişi kartının üstünde, üstünde durulan hamlenin canlandırmalı penceresi; ışın tutmaz.")]
        [SerializeField] RaidMovePopupView movePopup;
        public RaidMovePopupView MovePopup => movePopup;
        [Tooltip("İlk baskının tanıtımı: tahtada yanan şeyin yanındaki kısa pencere (RaidCue açar); ışın tutmaz.")]
        [SerializeField] RaidGuidePopupView guidePopup;
        public RaidGuidePopupView GuidePopup => guidePopup;
        public bool IntroPlaying => commands != null && commands.IntroPlaying;
        [Tooltip("Sol altta saha günlüğü: makine evresinde kendiliğinden, oyuncunun sırasında TELSİZ ya da L ile; açıkken kişi kartı gizli.")]
        [SerializeField] RaidFieldLogView fieldLog;
        [Tooltip("Sağ altta üstüne gelinen karenin kartı; üstüne gelinmemişken kapalı.")]
        [SerializeField] RaidInspectCardView inspectCard;
        [Header("Onaylar (Ek5-V216: basılan düğmenin yanında, perdesiz)")]
        [Tooltip("Sağ altta Geri al ile EMRİ İLET'in yerinde.")]
        [SerializeField] RaidConfirmPanelView endConfirm;
        [Tooltip("GERİ ÇEKİL'in altında.")]
        [SerializeField] RaidConfirmPanelView retreatConfirm;
        [Tooltip("Üst ortadaki geçici olay şeridi; haber yokken kapalı.")]
        [SerializeField] RaidEventStripView eventStrip;
        [Header("Bütün sıra kutuları (Ek 5)")]
        [Tooltip("SIRA düğmesi: basılı tutmak Alt ile aynıdır (Ek5-S25).")]
        [SerializeField] UiHoverTarget ordersButton;

        IRaidDataSource source; IRaidCommands commands;
        public RaidViewModel Current => source?.Current;
        /// <summary>İşaretin yaktığı yerler (<c>RaidCue</c>).</summary>
        public RaidPersonCardView PersonCard => personCard;
        public RaidCommandView Command => command;
        /// <summary>Bütün makinelerin sıra kutuları açık tutuluyor mu (Alt ya da SIRA basılı; Ek 5, Ek5-D1a). Yalnız sunum: komut değildir,
        /// kayda yazılmaz. Değişince <see cref="OrdersHeldChanged"/>; veri kaynağı etiketlerin odağına taşır.</summary>
        public bool OrdersHeld { get; private set; }
        public event System.Action<bool> OrdersHeldChanged;
        bool ordersByCode;

        /// <summary>Renk: baskın teması (raid_tokens.json), yoksa masa teması, yoksa sığınak teması.</summary>
        public static Color C(string key)
        {
            if (RaidTheme.Active != null && RaidTheme.Active.TryGet(key, out var c)) return c;
            if (DeskTheme.Active != null && DeskTheme.Active.TryGet(key, out c)) return c;
            return SiginakTheme.Active.ColorOf(key);
        }

        void OnEnable()
        {
            source = dataSource as IRaidDataSource; commands = commandSource as IRaidCommands;
            if (source == null || commands == null) return;
            source.Changed += Render; DeskLoc.Instance.Changed += Refresh;
            topButtons.Bind(commands); command.Bind(commands);
            endConfirm.Bind(commands.EndTurn, commands.CancelPending); retreatConfirm.Bind(commands.RequestRetreat, commands.CancelPending);
            personCard.Bind(commands); if (panels != null) panels.Bind(commands); if (resultCard != null) resultCard.Bind(commands); Refresh();
        }

        void OnDisable()
        {
            if (source != null) source.Changed -= Render; DeskLoc.Instance.Changed -= Refresh;
            topButtons.Unbind(); command.Unbind();
            endConfirm.Unbind(); retreatConfirm.Unbind();
            personCard.Unbind(); if (panels != null) panels.Unbind(); if (resultCard != null) resultCard.Unbind();
            ordersByCode = false; SetOrders(false);
            if (movePopup != null) movePopup.Hide();
            if (guidePopup != null) guidePopup.Hide();
        }

        void Refresh() { if (source?.Current != null) Render(source.Current); }

        public void Render(RaidViewModel vm)
        {
            if (phaseLine != null) phaseLine.Render(vm);
            if (phaseBand != null) phaseBand.Render(vm, IntroPlaying);
            turnPanel.Render(vm); stationPanel.Render(vm); topButtons.Render(vm, OrdersHeld);
            command.Render(vm); Confirms(vm);
            personCard.Render(vm); fieldLog.Render(vm.FieldLog); inspectCard.Render(vm.RulesOpen ? null : vm.HoverCard); eventStrip.Render(vm);
            if (radio != null) { radio.Room = RadioRoom(); radio.Render(vm.Radio, vm.RadioHold); radio.Paused = vm.Paused; }
            if (cornerGroup != null) { cornerGroup.blocksRaycasts = !vm.Finished; cornerGroup.interactable = !vm.Finished; }
            if (panels != null) panels.Render(vm);
            if (resultCard != null) resultCard.Render(vm);
        }

        /// <summary>Telsiz kutusuna alt kenarda kalan yer: en geniş kişi kartı ile Geri al'ın arası (soldan ve sağdan px).</summary>
        static Vector2 RadioRoom()
        {
            var t = RaidTheme.Active;
            if (t == null) return Vector2.zero;
            const string K = "hud.ek5.";
            float gap = t.Number(K + "radio.roomGapPx");
            return new Vector2(t.Number(K + "card.atPx[0]") + t.Number(K + "card.baseWidthPx") + t.Number(K + "card.maxBoxes") * (t.Number(K + "card.box.sizePx[0]") + t.Number(K + "card.box.gapPx")) + gap,
                t.Number(K + "undo.atPx[0]") + t.Number(K + "undo.sizePx[0]") + gap);
        }

        /// <summary>İki onay; inceleme kartı emrin onayının üstünde durur.</summary>
        void Confirms(RaidViewModel vm)
        {
            endConfirm.Render(RaidConfirmText.TitleOf(vm), RaidConfirmText.ActionOf(vm), RaidConfirmText.End(vm));
            retreatConfirm.Render(Loc.T("GERİ ÇEKİL"), Loc.T("GERİ ÇEKİL"), RaidConfirmText.Retreat(vm));
            var t = RaidTheme.Active;
            if (t != null) inspectCard.StandOnConfirm(endConfirm.Height > 0 ? t.Number("hud.ek5.confirm.atPx[1]") + endConfirm.Height + t.Number("hud.ek5.confirm.inspectGapPx") : 0);
        }

        void Update()
        {
            if (cornerGroup != null)
            {
                float alpha = Mathf.MoveTowards(cornerGroup.alpha, Current?.Finished == true ? 0 : 1, Time.unscaledDeltaTime / .2f);
                if (cornerGroup.alpha != alpha) cornerGroup.alpha = alpha;
            }
            StepMovePopup();
            // Giriş geçişi sürerken tuş okunmaz (atlama tuşu baskına ulaşmaz) ve haber şeridi beklemede kalır: açılıştaki haber geçişten sonra başlar
            if (commands != null && commands.IntroPlaying) return;
            // Sahne açılırkenki uzun kare haberin süresinden yemez
            eventStrip.Step(Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime));
            Orders();
            var k = Keyboard.current; if (k == null || commands == null) return;
            // 1–3 kadronun sırası: Teknisyen ve seçilen iki uzman; 4 tesis aşama 9'un köpeği (birim kimliğiyle; seçili köpekteyken
            // sıradaki köpek). Köpeksiz kadroda dördüncü yok: 4 etkisiz
            var roster = Current?.Team;
            if (roster != null) for (int i = 0; i < roster.Length && i < DigitKeys.Length; i++)
                if (k[DigitKeys[i]].wasPressedThisFrame) { if (roster[i].UnitId > 0) commands.SelectUnitId(roster[i].UnitId); else commands.SelectUnit(roster[i].Letter); }
            if (SwitchesPerson(k[NextPersonKey].wasPressedThisFrame, k.altKey.isPressed || k.shiftKey.isPressed || k.ctrlKey.isPressed || k.leftMetaKey.isPressed || k.rightMetaKey.isPressed, Typing())) commands.SelectNextUnit();
            foreach (var (key, id) in LetterKeys) if (k[key].wasPressedThisFrame) Dispatch(id);
            if (SendsOrder(k.enterKey.wasPressedThisFrame, k.altKey.isPressed, Current)) commands.EndTurn();
            if (k.escapeKey.wasPressedThisFrame || Mouse.current?.rightButton.wasPressedThisFrame == true) commands.CancelPending();
            if (k.f1Key.wasPressedThisFrame && !k.shiftKey.isPressed && !k.ctrlKey.isPressed || k.slashKey.wasPressedThisFrame && k.shiftKey.isPressed) commands.ToggleRules();
            if (TurnsRules(Current) && k.leftArrowKey.wasPressedThisFrame != k.rightArrowKey.wasPressedThisFrame) commands.TurnRules(k.rightArrowKey.wasPressedThisFrame);
            if (k.spaceKey.wasPressedThisFrame) commands.SpeedUpMachines(!(Current?.FastMachines ?? false));
        }

        void StepMovePopup()
        {
            if (movePopup == null) return;
            bool open = RaidMovePopupView.Allowed(Current, commands != null && commands.IntroPlaying);
            movePopup.Step(open ? personCard.Hovered : null, personCard.Panel, Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Baskının harf tuşları (tek kaynak; sahne testi tekilliği ve rakam, Enter, Esc, F1, Boşluk ile çakışmamayı denetler): Q yetenek,
        /// E tesis hamlesi (aşama 7; örnek tahtada etkisiz), R ekipman eylemi (aşama 9; örnek tahtada etkisiz), Z geri al, L saha günlüğü.
        /// </summary>
        public static readonly (Key key, string id)[] LetterKeys = { (Key.Q, "ability"), (Key.E, "action"), (Key.R, "gear"), (Key.Z, "undo"), (Key.L, "log") };
        /// <summary>Kişi seçmenin rakam tuşları (kadro sırası; dördüncüsü aşama 9'un köpeği).</summary>
        public static readonly Key[] DigitKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
        /// <summary>Kadroda sıradaki kişiye geçen tuş (Ek5-E5b; PROMPT_rev6_ek5.md §3.7 "Tab ve 1–3").</summary>
        public const Key NextPersonKey = Key.Tab;
        /// <summary>
        /// Tab kişi değiştirir mi: yalnız tek başına basılınca. Alt, Ctrl ve Cmd ile pencere değiştirir (işletim sistemi), Shift ile Steam'in
        /// katmanını açar; metin alanında alan değiştirir.
        /// </summary>
        public static bool SwitchesPerson(bool tab, bool modifier, bool typing) => tab && !modifier && !typing;
        /// <summary>Geri çekilmenin onayı açıkken Enter bir şey yapmaz (Ek5-S120): onay GERİ ÇEKİL ile verilir, Esc ya da Vazgeç ile kapanır.</summary>
        public static bool EnterWorks(RaidViewModel vm) => vm == null || !vm.RetreatArmed;
        /// <summary>Enter emri iletir mi (Ek5-S108 b): Alt ile basılınca hayır, Windows'ta Alt + Enter tam ekranı açıp kapatır. Alt: sol, sağ ya da AltGr.</summary>
        public static bool SendsOrder(bool enter, bool alt, RaidViewModel vm) => enter && !alt && EnterWorks(vm);
        /// <summary>← ve → KURALLAR kartının sayfasını çevirir mi (Ek5-I6a): yalnız kart açıkken; duraklatmada öbür panel tuşları gibi işlemez.</summary>
        public static bool TurnsRules(RaidViewModel vm) => vm != null && vm.RulesOpen && !vm.Paused;
        /// <summary>Basılı tutulunca bütün sıra kutularını açan tuşlar (SIRA düğmesinin tuşu).</summary>
        public static readonly Key[] OrderKeys = { Key.LeftAlt, Key.RightAlt };

        void Dispatch(string id)
        {
            switch (id)
            {
                case "ability": commands.ArmAbility(); break;
                case "action": commands.ArmAction(); break;
                case "gear": commands.ArmGear(); break;
                case "undo": commands.Undo(); break;
                case "log": commands.ToggleLog(); break;
            }
        }

        /// <summary>
        /// Alt ya da SIRA basılı tutulunca bütün sıra kutuları açılır mı (Ek 5, Ek5-D1a; PROMPT_rev6_ek5.md §3.6, Ek5-S25, Ek5-V20). Tuş olayı
        /// tüketilmez, yalnız basılı olup olmadığı okunur. Kural:
        /// <list type="bullet">
        /// <item>Alt + Tab (pencere değiştirme) sayılmaz; pencere odağını yitirince Input System tuşu kendisi bırakır.</item>
        /// <item>Metin alanına yazılırken Alt (AltGr harfleri) sayılmaz; SIRA sayılır.</item>
        /// <item>Tahtayı tıklamaya kapatan pencere açıkken (duraklatma, geri çekilme onayı, sonuç kartı) ikisi de sayılmaz: tahtada
        /// üstüne gelme de o zaman kapalıdır. Saha günlüğü, kurallar kartı ve EMRİ İLET onayı tahtayı açık bırakır, engel olmaz.</item>
        /// <item>Makine evresinde de geçerlidir.</item>
        /// </list>
        /// Basılı tutma sürerken pencere açılırsa kutular kapanır, kapanınca yeniden açılır.
        /// </summary>
        public static bool ShowsOrders(bool alt, bool tab, bool typing, bool button, RaidViewModel vm) =>
            vm != null && !vm.Finished && !vm.Paused && !vm.RetreatArmed && (button || alt && !tab && !typing);

        /// <summary>SIRA'nın basılı tutulması koddan (R05 kare adımı, testler); bırakılana dek sürer, aynı kuraldan geçer.</summary>
        public void HoldOrders(bool held) { ordersByCode = held; Orders(); }

        void Orders()
        {
            var k = Keyboard.current;
            bool alt = false;
            if (k != null) foreach (var key in OrderKeys) alt |= k[key].isPressed;
            SetOrders(ShowsOrders(alt, alt && k.tabKey.isPressed, alt && Typing(), ordersByCode || ordersButton != null && ordersButton.Pressed, Current));
        }

        void SetOrders(bool held)
        {
            if (held == OrdersHeld) return;
            OrdersHeld = held;
            if (topButtons != null) topButtons.ShowOrdersHeld(held);
            OrdersHeldChanged?.Invoke(held);
        }

        static bool Typing()
        {
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            return selected != null && (selected.GetComponentInParent<TMP_InputField>() != null || selected.GetComponentInParent<InputField>() != null);
        }
    }
}
