using System;
using Corrigible.Core;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// R2 puantaj saati: kayıt kartı, iki tıklı yeni harekât ve fiziksel zımba. Rev6 Aşama 2: üzerine gelince kart raftan kalkar
    /// (M2: 45 mm yukarı, 8 mm öne, −0,035 rad); kayıt yoksa sol rafın kepengi iner; damgada yelkovan bir dakika atlar ve zımbanın
    /// amber lambası giriş bitene dek yanık kalır. Ek 4 · E1 (K9, K10): saatin üç penceresi vardiya numarasının birer rakamı
    /// (14 → "0 1 4"); kartın damga satırları bitmiş vardiyaların son sekizi ("V.006" … "V.013", eskiden yeniye, yukarıdan aşağı);
    /// damgada başlanan vardiya yeni satır olarak basılır (sekiz doluysa liste bir kayar).
    /// Öğretici (21 Aralık 2026, Ö-K4): yeni harekât seçilince boş kartın önüne REHBERLİ ve REHBERSİZ fişleri iner; seçilen fiş
    /// harekâtı başlatır (<see cref="ChosenGuided"/>), başka yere tık ya da Esc seçimi geri alır.
    /// </summary>
    public sealed class TimeClock : MonoBehaviour
    {
        [SerializeField] DeskTarget clockTarget;
        [Header("Komutanın kartı")]
        [SerializeField] DeskTarget cardTarget;
        [SerializeField] Transform card;
        [SerializeField] TMP_Text cardSummary, cardFree;
        [Tooltip("Kartın damga satırları, yukarıdan aşağı (Ek 4 · K10: sağ sütun, bitmiş vardiyaların son sekizi).")]
        [SerializeField] TMP_Text[] stampRows = Array.Empty<TMP_Text>();
        [SerializeField] Transform cardTilt;
        [SerializeField] GameObject voidTag;
        [SerializeField] TMP_Text voidText;
        [Header("Boş kartlar")]
        [SerializeField] DeskTarget stackTarget;
        [SerializeField] Transform blank;
        [SerializeField] TMP_Text newCardShift, newCardFree;
        [Tooltip("Boş kartın ilk damga satırı: yeni harekâtın damgasında \"V.001\" basılır.")]
        [SerializeField] TMP_Text freshRow;
        [SerializeField] Transform clip;
        [SerializeField] float clipOpenDeg = -70;
        [Header("Saat")]
        [SerializeField] Transform slotAbove, slotIn, plunger;
        [SerializeField] float plungerDrop = .012f;
        [SerializeField] PartDriver clipPart, tiltPart, plungerPart, lampPart, hourPart, minutePart;
        [Tooltip("Eski sayaç tamburları (Ek 4'te boş; pencereler yazıyla).")]
        [SerializeField] CounterWheel[] digits = Array.Empty<CounterWheel>();
        [Tooltip("Saatin üç penceresi, soldan sağa: vardiya numarasının yüzler, onlar, birler basamağı (Ek 4 · K9).")]
        [SerializeField] TMP_Text[] windows = Array.Empty<TMP_Text>();
        [Header("Rev6 menüsü")]
        [Tooltip("Kartın üzerine gelince kalkan ara düğümü (kıskaç eğiminden ayrı); boşsa kart kalkmaz.")]
        [SerializeField] Transform cardHover;
        [Tooltip("Kayıt yokken DEVAM rafını örten kepenk (rayın altından boy ölçeğiyle iner: y 0 açık, 1 kapalı).")]
        [SerializeField] Transform shutter;
        [Tooltip("Damgadan sonra zımbanın lambası yanık kalır (giriş dizisi).")]
        [SerializeField] bool holdLampAfterPunch = true;
        [Tooltip("Boş deste rafta görünür kart olarak durur (Rev6: V.001 yazısı baştan basılı).")]
        [SerializeField] bool showBlankCode;
        [Header("Öğretici seçimi (21 Aralık 2026, Docs/OGRETICI-TASARIMI.md Ö-K4)")]
        [Tooltip("Yeni harekât seçilince boş kartın önüne inen iki fiş (REHBERLİ / REHBERSİZ). Bağlı değilse seçim sorulmaz, harekât rehberli başlar.")]
        [SerializeField] GameObject guideChoice;
        [SerializeField] DeskTarget guidedTarget, unguidedTarget;
        [SerializeField] TMP_Text guidedText, unguidedText;

        static readonly string VoidSource = Loc.N("İPTAL EDİLİR\nV.{0:000}"),
            ArmLine = Loc.N("Kıskacı kaldır, yeniden bas: eski kart iptal edilir."),
            ConfirmLine = Loc.N("2. tık onaylar · 4 sn"),
            GuidedSlip = Loc.N("REHBERLİ\nADIM ADIM"),
            UnguidedSlip = Loc.N("REHBERSİZ\nÖĞRETİCİ YOK"),
            GuidedTitle = Loc.N("REHBERLİ"),
            GuidedLine = Loc.N("Adım adım öğretici: önce sığınak, sonra ilk baskın."),
            GuidedLine2 = Loc.N("İlk baskın sabit öğretici odada oynanır."),
            UnguidedTitle = Loc.N("REHBERSİZ"),
            UnguidedLine = Loc.N("Öğretici yok; ilk baskın rastgele odada."),
            UnguidedLine2 = Loc.N("Yeni şeyler ilk görüldüğünde kısa notla tanıtılır.");
        static SiginakTheme T => SiginakTheme.Active;
        bool hasCard, armed, punching, structured, choosing;
        Collider stackCollider;
        float armedAt, clipAngle, tilt, plungerRest, punchAt = -1;
        int shift, completed, freed, regions, minute = -1, minuteOffset;
        float hoverK, shutterK, shutterGoal;
        bool cardHovered, freshShown;
        Vector3 hoverRest;
        Quaternion hoverRestRot;
        int rowsLast;
        float rowAlpha = 1;
        TMP_Text newRow;
        public bool HasCard => hasCard;
        public bool Armed => armed;
        public bool Punching => punching;
        /// <summary>Öğretici seçimi açık: iki fiş boş kartın önünde, deste tıklanmaz (fişler destenin çarpıştırıcısının içinde kalır).</summary>
        public bool Choosing => choosing;
        /// <summary>Son seçim: <see cref="NewChosen"/> bundan sonra çağrılır (seçim bağlı değilse hep rehberli).</summary>
        public bool ChosenGuided { get; private set; } = true;
        public float PunchSeconds => N("cardLiftS", .12f) + T.NumberOf("motion.cardCarryS", .4f) + T.NumberOf("motion.cardPushS", .14f) + N("stampDownS", .1f) + N("stampReturnS", .2f);
        static float N(string key, float fallback) => T.NumberOf("motion.entrance." + key, fallback);
        public event Action ClockClicked, ContinueChosen, NewChosen, Stamped;
        /// <summary>Öğretici seçimi açıldı (giriş kamerayı saate getirir: fişler M0'da okunmaz).</summary>
        public event Action ChoiceOpened;
        public event Action<bool> ArmChanged;

        void Awake()
        {
            if(plunger)plungerRest=plunger.localPosition.y;
            if(clockTarget)clockTarget.Clicked+=()=>{if(hasCard&&!punching)ClockClicked?.Invoke();};
            if(cardTarget)cardTarget.Clicked+=()=>{if(hasCard&&!punching){Disarm();ContinueChosen?.Invoke();}};
            if(cardTarget)cardTarget.Hovered+=on=>cardHovered=on;
            if(cardHover){hoverRest=cardHover.localPosition;hoverRestRot=cardHover.localRotation;}
            if(stackTarget){stackTarget.Clicked+=Stack;stackCollider=stackTarget.GetComponent<Collider>();}
            var tag=stackTarget?stackTarget.Tag:null;
            if(guidedTarget){guidedTarget.Configure(GuidedTitle,GuidedLine,null,tag);guidedTarget.Clicked+=()=>Choose(true);}
            if(unguidedTarget){unguidedTarget.Configure(UnguidedTitle,UnguidedLine,null,tag);unguidedTarget.Clicked+=()=>Choose(false);}
            if(guideChoice)guideChoice.SetActive(false);
            SlipTexts();
            if(voidTag)voidTag.SetActive(false);
            foreach(var r in stampRows)if(r){rowAlpha=r.color.a;break;}
            if(freshRow)freshRow.text=string.Empty;
            if(shutter){shutterK=0;shutter.gameObject.SetActive(false);}
            if(hourPart)hourPart.Set(T.NumberOf("menu.clock.hourDeg", -250));
            if(showBlankCode&&blank){blank.gameObject.SetActive(true);if(newCardShift){newCardShift.gameObject.SetActive(true);newCardShift.text=Loc.F("V.{0:000}",1);}}
            DeskLoc.Instance.Changed+=Relabel;
        }
        void OnDestroy()=>DeskLoc.Instance.Changed-=Relabel;

        /// <summary>Eski tek satırlı kart bağlantısı; yeni model dört ayrı TMP yuvası kullanır.</summary>
        public void ShowCard(string summary,int shifts)
        {
            structured=false;
            hasCard=true;completed=Mathf.Max(0,shifts);shift=completed+1;
            if(card)card.gameObject.SetActive(true);
            SetShutter(false);
            if(cardSummary)cardSummary.text=summary;
            if(cardTarget)cardTarget.LineOverride=summary;
            RenderRows(completed);
            for(int i=0;i<digits.Length;i++)if(digits[i])digits[i].Set(Digit(i));
            // Pencere rakamı veri, çevrilmez (K9: pencere başına bir basamak)
            for(int i=0;i<windows.Length;i++)if(windows[i])windows[i].text=Digit(i).ToString(System.Globalization.CultureInfo.InvariantCulture);
            StackLine();
        }
        int Digit(int i)=>shift/(int)Mathf.Pow(10,2-i)%10;
        /// <summary>Damga satırları: <paramref name="last"/>'la biten son sekiz vardiya, eskiden yeniye; boş satırlar boş kalır (K10).</summary>
        void RenderRows(int last)
        {
            rowsLast=Mathf.Max(0,last);
            int n=stampRows.Length,first=Mathf.Max(1,rowsLast-n+1);
            for(int i=0;i<n;i++)if(stampRows[i])stampRows[i].text=first+i<=rowsLast?Loc.F("V.{0:000}",first+i):string.Empty;
        }
        /// <summary>Damgada basılan yeni satır (<paramref name="value"/> vardiyasının satırı), yoksa null.</summary>
        TMP_Text RowOf(int value){int n=stampRows.Length,first=Mathf.Max(1,rowsLast-n+1),i=value-first;return i>=0&&i<n?stampRows[i]:null;}
        public void ShowCard(int completedShifts,int free,int total)
        {
            freed=free;regions=total;
            ShowCard(Loc.F("V.{0:000} · özgür {1}/{2}",completedShifts+1,free,total),completedShifts);
            structured=true;
            Relabel();
        }
        void Relabel()
        {
            if(structured&&hasCard)
            {
                // Ek 4 · S2: "KOMUTAN / SIĞINAK 07" satırları kalktı
                if(cardSummary)cardSummary.text=Loc.F("V.{0:000}",shift);
                if(cardFree)cardFree.text=Loc.F("özgür {0}/{1}",freed,regions);
                // M2 etiketi: "DEVAM · V.014" / "tıkla: kart saate basılır" (EN "CONTINUE · S.014")
                if(cardTarget){cardTarget.DisplayTitleOverride=Loc.F("DEVAM · V.{0:000}",shift);cardTarget.LineOverride=Loc.T("tıkla: kart saate basılır");}
            }
            if(armed&&voidText)voidText.text=Loc.F(VoidSource,shift);
            if(showBlankCode&&newCardShift&&!punching)newCardShift.text=Loc.F("V.{0:000}",1);
            if(rowsLast>0)RenderRows(rowsLast);
            if(freshShown&&freshRow)freshRow.text=Loc.F("V.{0:000}",1);
            SlipTexts();
            StackLine();
        }
        /// <summary>Fişlerin yazısı ve etiketin ikinci satırı (o dilde; tek satır menünün ortasını kaplıyordu).</summary>
        void SlipTexts()
        {
            if(guidedText)guidedText.text=Loc.T(GuidedSlip);
            if(unguidedText)unguidedText.text=Loc.T(UnguidedSlip);
            if(guidedTarget)guidedTarget.Line2Override=Loc.T(GuidedLine2);
            if(unguidedTarget)unguidedTarget.Line2Override=Loc.T(UnguidedLine2);
        }
        void StackLine(){if(stackTarget)stackTarget.LineOverride=hasCard?Loc.T(armed?ConfirmLine:ArmLine):null;}
        /// <summary>Kartı gizler; <paramref name="lowerShutter"/> ise DEVAM kepengi iner (açılışta özet beklenirken inmez).</summary>
        public void HideCard(bool lowerShutter=true){hasCard=false;structured=false;if(card)card.gameObject.SetActive(false);if(lowerShutter)SetShutter(true);else{if(cardTarget)cardTarget.Interactable=false;if(clockTarget)clockTarget.Interactable=false;}StackLine();}
        /// <summary>DEVAM rafının kepengi (kayıt yok: iner, kart ve saat tıklanmaz).</summary>
        void SetShutter(bool down)
        {
            if(cardTarget)cardTarget.Interactable=!down;
            if(clockTarget)clockTarget.Interactable=!down;
            shutterGoal=down?1:0;
        }
        /// <summary>İmleç saatin, kartın ya da boş destenin üstünde mi (kurulu kıskaç başka yere tıkta kapanır).</summary>
        public bool PointerOnClock=>(clockTarget&&clockTarget.IsHovered)||(cardTarget&&cardTarget.IsHovered)||(stackTarget&&stackTarget.IsHovered)
            ||(guidedTarget&&guidedTarget.IsHovered)||(unguidedTarget&&unguidedTarget.IsHovered);
        /// <summary>Kepenk inik mi (kayıt yok).</summary>
        public bool ShutterDown=>!hasCard;
        void Stack()
        {
            if(punching)return;
            if(choosing)return;
            // Ö-K4: yeni harekât rehberli mi rehbersiz mi diye sorar (kayıt varken iptal onayından sonra); fişler bağlı değilse rehberli başlar
            if(!hasCard||armed){Disarm();if(guideChoice&&guidedTarget&&unguidedTarget)OpenChoice();else{ChosenGuided=true;NewChosen?.Invoke();}return;}
            armed=true;armedAt=Time.unscaledTime;
            if(voidText)voidText.text=Loc.F(VoidSource,shift);
            if(voidTag)voidTag.SetActive(true);
            StackLine();ArmChanged?.Invoke(true);
        }
        /// <summary>Kıskacı kapatır ve açık öğretici seçimini geri alır (başka yere tık, Esc, sağ tık, DEVAM, son şalter).</summary>
        public void Disarm()
        {
            CloseChoice();
            if(!armed)return;armed=false;if(voidTag)voidTag.SetActive(false);StackLine();ArmChanged?.Invoke(false);
        }
        void OpenChoice()
        {
            choosing=true;SlipTexts();guideChoice.SetActive(true);
            if(stackCollider)stackCollider.enabled=false;
            ChoiceOpened?.Invoke();
        }
        void CloseChoice()
        {
            if(!choosing)return;
            choosing=false;if(guideChoice)guideChoice.SetActive(false);
            if(stackCollider)stackCollider.enabled=true;
        }
        void Choose(bool guided)
        {
            if(!choosing||punching)return;
            CloseChoice();ChosenGuided=guided;NewChosen?.Invoke();
        }
        public void Punch(bool fresh,Action done)
        {
            var c=fresh?blank:card;
            if(!c||!slotAbove||!slotIn){Stamped?.Invoke();done?.Invoke();return;}
            c.gameObject.SetActive(true);
            if(fresh)
            {
                if(newCardShift)newCardShift.text=Loc.F("V.{0:000}",1);
                if(newCardFree)newCardFree.text=string.Empty;
                if(freshRow)freshRow.text=string.Empty;
            }
            punching=true;StartCoroutine(PunchRoutine(c,fresh,done));
        }
        System.Collections.IEnumerator PunchRoutine(Transform c,bool fresh,Action done)
        {
            // Kalkık kart (M2 üzerine gelme) zımbaya kalktığı yerden gider: kalkış kökün pozuna katılır, ara düğüm dinlenmeye döner
            if(!fresh&&cardHover&&cardHover.IsChildOf(c)&&hoverK>0)
            {
                Vector3 hp=cardHover.position;Quaternion hr=cardHover.rotation;
                cardHover.localPosition=hoverRest;cardHover.localRotation=hoverRestRot;hoverK=0;
                c.rotation=hr*Quaternion.Inverse(cardHover.rotation)*c.rotation;
                c.position+=hp-cardHover.position;
            }
            Vector3 p0=c.position;Quaternion r0=c.rotation;
            float lift=N("cardLiftS",.12f),carry=T.NumberOf("motion.cardCarryS",.4f),push=T.NumberOf("motion.cardPushS",.14f);
            for(float t=0;t<lift;t+=Time.unscaledDeltaTime){c.position=p0+Vector3.up*(.012f*Ease(t/lift));yield return null;}
            var raised=c.position;
            // Ek 4 · E1: kart saatin önünden geçer (yarık ön yüzde; düz yol saat gövdesinin içinden geçiyordu). Yol karesel eğri:
            // ara nokta kartın kendi hizasında, derinlikte yuvanın üstündeki noktanın carryFrontM önünde (kartın yüzü yönünde).
            // Kart önce öne çıkar, yana geç kayar; yayın yüksekliği carryArcM.
            Vector3 above=slotAbove.position,front=r0*Vector3.back;
            Vector3 via=raised+front*(Vector3.Dot(above-raised,front)+T.NumberOf("menu.clock.carryFrontM",.08f));
            for(float t=0;t<carry;t+=Time.unscaledDeltaTime)
            {
                float k=Ease(t/carry),m=1-k;
                c.SetPositionAndRotation(m*m*raised+2*m*k*via+k*k*above+Vector3.up*Mathf.Sin(k*Mathf.PI)*T.NumberOf("menu.clock.carryArcM",.08f),Quaternion.Slerp(r0,slotAbove.rotation,k));yield return null;
            }
            for(float t=0;t<push;t+=Time.unscaledDeltaTime){c.SetPositionAndRotation(Vector3.Lerp(slotAbove.position,slotIn.position,t/push),slotIn.rotation);yield return null;}
            c.SetPositionAndRotation(slotIn.position,slotIn.rotation);
            float down=N("stampDownS",.1f),up=N("stampReturnS",.2f);
            for(float t=0;t<down;t+=Time.unscaledDeltaTime){SetPlunger(t/down);yield return null;}
            SetPlunger(1);minuteOffset++;minute=-1;Stamped?.Invoke();punchAt=Time.unscaledTime;
            // K10: başlanan vardiya yeni damga satırı olarak basılır (sekiz doluysa liste bir kayar); yeni kartta "V.001"
            if(fresh){if(freshRow){freshRow.text=Loc.F("V.{0:000}",1);freshShown=true;}newRow=freshRow;}
            else{RenderRows(shift);newRow=RowOf(shift);}
            if(newRow){newRow.transform.localScale=Vector3.zero;newRow.alpha=0;}
            for(float t=0;t<up;t+=Time.unscaledDeltaTime){SetPlunger(1-t/up);yield return null;}
            SetPlunger(0);punching=false;done?.Invoke();
        }
        void SetPlunger(float k)
        {
            if(plungerPart){plungerPart.Set(-plungerDrop*Mathf.Clamp01(k));return;}
            if(plunger){var p=plunger.localPosition;p.y=plungerRest-plungerDrop*Mathf.Clamp01(k);plunger.localPosition=p;}
        }
        void Update()
        {
            if(armed&&Time.unscaledTime-armedAt>T.NumberOf("motion.coverAutoCloseS",4))Disarm();
            float dt=Time.unscaledDeltaTime;
            clipAngle=Mathf.MoveTowards(clipAngle,armed?clipOpenDeg:0,Mathf.Abs(clipOpenDeg)/N("clipS",.15f)*dt);
            if(clipPart)clipPart.Set(clipAngle);else if(clip)clip.localRotation=Quaternion.Euler(clipAngle,0,0);
            tilt=Mathf.MoveTowards(tilt,armed?1:0,dt/N("cardTiltS",.2f));
            if(tiltPart)tiltPart.Set(-14*tilt);else if(cardTilt)cardTilt.localRotation=Quaternion.Euler(-14*tilt,0,0);
            if(lampPart)lampPart.SetSwap(punchAt>=0&&(holdLampAfterPunch||Time.unscaledTime-punchAt<N("clockLampS",.08f))?1:0);
            if(shutter)
            {
                shutterK=Mathf.MoveTowards(shutterK,shutterGoal,dt/Mathf.Max(.01f,T.NumberOf("menu.rev6.shutterS",.35f)));
                var sc=shutter.localScale;sc.y=Mathf.Max(.001f,Ease(shutterK));shutter.localScale=sc;
                if(shutter.gameObject.activeSelf!=shutterK>.002f)shutter.gameObject.SetActive(shutterK>.002f);
            }
            if(cardHover)
            {
                // M2: kart raftan kalkar (dünya ölçüsünde; kart ölçekli olsa da milimetreler korunur)
                hoverK=Mathf.MoveTowards(hoverK,cardHovered&&hasCard&&!punching?1:0,dt/Mathf.Max(.01f,T.NumberOf("menu.rev6.hoverM2.liftS",.15f)));
                float k=Ease(hoverK);
                var parent=cardHover.parent;
                Vector3 world=new Vector3(0,T.NumberOf("menu.rev6.hoverM2.cardLiftMm",45),0)/1000f-(parent?parent.forward:Vector3.forward)*T.NumberOf("menu.rev6.hoverM2.cardFwdMm",8)/1000f;
                Vector3 local=parent?parent.InverseTransformVector(world):world;
                cardHover.localPosition=hoverRest+local*k;
                cardHover.localRotation=hoverRestRot*Quaternion.Euler(0,0,T.NumberOf("menu.rev6.hoverM2.cardRotRad",-.035f)*Mathf.Rad2Deg*k);
            }
            if(newRow)
            {
                // Yeni damga satırı punchHoleS içinde ölçek ve alfayla belirir
                float k=Mathf.Clamp01((Time.unscaledTime-punchAt)/N("punchHoleS",.3f));
                newRow.transform.localScale=Vector3.one*k;newRow.alpha=rowAlpha*k;
                if(k>=1)newRow=null;
            }
            int m=(int)(Time.unscaledTime/60)+minuteOffset;
            if(minutePart&&minute!=m){minute=m;minutePart.Set(-Mathf.Repeat(T.NumberOf("menu.clock.minuteDeg",-120)*-1+minute*6,360));}
        }
        static float Ease(float t)=>t<.5f?2*t*t:1-Mathf.Pow(-2*t+2,2)/2;
    }
}
