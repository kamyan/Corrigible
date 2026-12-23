using System;
using TMPro;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// Sayaç rafının tek modülü (K1 notu): pencerede tam sayı çarkları ve üst sınır eki (“/” + değer; değeri
    /// <see cref="CounterBank"/> verir). Değer değişince çarklar sağdan sola 0,12 s arayla yuvarlanır, altına ± fişi asılır.
    /// Sayaç rayı (22 Aralık 2026): FON raydan kalkınca onda bir çarkı, virgül ve titreme de kalktı (fon 23 Aralık 2026'da
    /// oyundan da kalktı).
    /// </summary>
    public sealed class CounterModule : MonoBehaviour
    {
        [Tooltip("Tam sayı haneleri, soldan sağa.")]
        [SerializeField] CounterWheel[] wheels = Array.Empty<CounterWheel>();
        [SerializeField] TMP_Text suffix;
        [SerializeField] DeltaSlip slip;

        [Tooltip("Vardiya raporunun özet gözünde modülün kalkma ölçüsü (bunun 0,8 katı; Revizyon 2 · S5).")]
        [SerializeField, Min(0)] float shakeMeters = 0.0025f;

        double value;
        long shown = -1;
        Vector3 rest;
        // Modülün çocuğu olmayan çarklar (Revizyon 3: tamburlar sayaç rafı modelinin parçası); kalkma onlara da uygulanır
        Transform[] outside = Array.Empty<Transform>();
        Vector3[] outsideRest = Array.Empty<Vector3>();
        float raised;

        public event Action Ticked;
        public double Value => value;
        public double Max => Math.Pow(10, wheels.Length) - 1;

        public void Configure(CounterWheel[] integerWheels, TMP_Text suffixText, DeltaSlip deltaSlip)
        {
            wheels = integerWheels; suffix = suffixText; slip = deltaSlip;
        }

        void Awake()
        {
            rest = transform.localPosition;
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var w in wheels) if (w != null && !w.transform.IsChildOf(transform)) list.Add(w.transform);
            outside = list.ToArray();
            outsideRest = new Vector3[outside.Length];
            for (int i = 0; i < outside.Length; i++) outsideRest[i] = outside[i].localPosition;
            foreach (var w in wheels) if (w != null) w.Ticked += Tick;
        }

        void OnDestroy()
        {
            foreach (var w in wheels) if (w != null) w.Ticked -= Tick;
        }

        void Tick() => Ticked?.Invoke();

        /// <summary>
        /// Değeri gösterir. Gösterilen hane (aşağı yuvarlanmış) değişmişse ve <paramref name="animate"/> ise çarklar döner
        /// ve fark fişi asılır; ilk gösterimde ya da animasyonsuz hemen oturur. <paramref name="rollSeconds"/> çark dönüş
        /// süresi (negatifse token); <paramref name="withSlip"/> false ise fiş asılmaz (vardiya dizisi fişleri kendisi iğneler).
        /// </summary>
        public void Show(double v, string suffixText, bool animate, float delay = 0, float rollSeconds = -1, bool withSlip = true)
        {
            if (suffix != null && suffix.text != (suffixText ?? "")) suffix.text = suffixText ?? "";
            v = Math.Max(0, Math.Min(Max, v));
            long scaled = (long)Math.Floor(v + 1e-6);
            if (shown < 0 || !animate || !Application.isPlaying)
            {
                for (int i = 0; i < wheels.Length; i++) wheels[i].Set(Digit(scaled, IntegerPlace(i)));
                shown = scaled; value = v;
                return;
            }
            value = v;
            if (scaled == shown) return;
            int direction = Math.Sign(scaled - shown);
            var t = SiginakTheme.Active;
            float roll = rollSeconds > 0 ? rollSeconds : t.Number("motion.counterRollS", 0.35f), step = t.Number("motion.counterWheelDelayS", 0.12f);
            int order = 0;
            for (int i = wheels.Length - 1; i >= 0; i--)
            {
                int digit = Digit(scaled, IntegerPlace(i));
                if (digit != wheels[i].Digit) wheels[i].RollTo(digit, direction, roll, delay + order * step);
                order++;
            }
            if (withSlip && slip != null)
            {
                // Artı yeşil, eksi mürekkep: kırmızı yalnız işgal ve tehdit içindir (Revizyon 2 · renk kuralı)
                double delta = scaled - shown;
                slip.Show(DeskFormat.Signed(delta, 0), t.ColorOf(delta > 0 ? "status.good" : "ink"));
            }
            shown = scaled;
        }

        /// <summary>Vardiya raporu: fişe verilen farkı (“+0,4”, “±0”) yazar ve <see cref="Unpin"/> gelene kadar asılı tutar.</summary>
        public void Pin(string text, Color ink)
        {
            if (slip != null) slip.Show(text, ink, true);
        }

        public void Unpin()
        {
            if (slip != null && slip.Visible) slip.Release();
        }

        /// <summary>Fark fişinin dinlenme metni (KOS aşama 4; <see cref="DeltaSlip.SetRest"/>); null kaldırır.</summary>
        public void SetRest(string text, Color ink)
        {
            if (slip != null) slip.SetRest(text, ink);
        }

        /// <summary>Fark fişi (testler).</summary>
        public DeltaSlip Slip => slip;

        /// <summary>Vardiya raporunun özet gözünün üzerine gelince modül (ve fişi) biraz kalkar (Revizyon 2 · S5).</summary>
        public void Raise(bool on)
        {
            float target = on ? shakeMeters * 0.8f : 0;
            if (Mathf.Approximately(raised, target)) return;
            raised = target;
            Offset(Vector3.up * raised);
        }

        /// <summary>Modülü (ve dışarıdaki çarkları aynı dünya kaymasıyla) dinlenme yerinden kaydırır.</summary>
        void Offset(Vector3 local)
        {
            transform.localPosition = rest + local;
            if (outside.Length == 0) return;
            var world = transform.parent != null ? transform.parent.TransformVector(local) : local;
            for (int i = 0; i < outside.Length; i++)
                if (outside[i] != null) outside[i].localPosition = outsideRest[i] + (outside[i].parent != null ? outside[i].parent.InverseTransformVector(world) : world);
        }

        /// <summary>i. çarkın (soldan) değerdeki basamağı.</summary>
        int IntegerPlace(int i) => wheels.Length - 1 - i;

        static int Digit(long scaled, int place)
        {
            for (int k = 0; k < place; k++) scaled /= 10;
            return (int)(scaled % 10);
        }
    }
}
