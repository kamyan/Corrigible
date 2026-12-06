using System;
using System.Collections.Generic;
using UnityEngine;

namespace Corrigible.Desk
{
    /// <summary>
    /// JSON token dosyasından düzleştirilmiş tema: renkler, sayılar ve metin değerleri JSON yoluyla (“status.threat”,
    /// “desk.bar.widths.trust”, “rules.vinc.pattern”) saklanır. İçeriği editördeki içe aktarıcı doldurur; bileşenler sabit hex
    /// ya da ölçü yazmaz. Metin değerleri (desen adı, doku adı, damga kenarı) yalnız teknik değerlerdir: oyuncuya görünen
    /// metin tokendan okunmaz, <c>Loc</c> ile gelir.
    /// </summary>
    public abstract class TokenTheme : ScriptableObject
    {
        [Serializable] public struct NamedColor { public string key; public Color color; }
        [Serializable] public struct NamedFloat { public string key; public float value; }
        [Serializable] public struct NamedString { public string key; public string value; }

        public List<NamedColor> colors = new List<NamedColor>();
        public List<NamedFloat> numbers = new List<NamedFloat>();
        /// <summary>
        /// Renk ya da sayı olmayan değerler: damga kenarı (“stamp.free.edge” = round), ışık türü, doku adı, şart deseni.
        /// Alan adı Revizyon 6'dan önce <see cref="SiginakTheme"/>'deydi; Unity alanı adıyla serileştirdiği için asset'ler korunur.
        /// </summary>
        public List<NamedString> strings = new List<NamedString>();

        Dictionary<string, Color> colorMap;
        Dictionary<string, float> numberMap;
        Dictionary<string, string> stringMap;

        protected virtual void OnEnable() => Invalidate();
        protected virtual void OnValidate() => Invalidate();

        /// <summary>İçe aktarmadan sonra arama tablolarını yeniden kurdurur.</summary>
        public virtual void Invalidate() { colorMap = null; numberMap = null; stringMap = null; }

        void Index()
        {
            colorMap = new Dictionary<string, Color>(colors.Count);
            foreach (var c in colors) colorMap[c.key] = c.color;
            numberMap = new Dictionary<string, float>(numbers.Count);
            foreach (var n in numbers) numberMap[n.key] = n.value;
        }

        public bool TryGet(string key, out Color color)
        {
            if (colorMap == null) Index();
            return colorMap.TryGetValue(key, out color);
        }

        /// <summary>Anahtarın rengi; yoksa eflatun (eksik anahtar hemen görünsün).</summary>
        public Color Get(string key) => TryGet(key, out var c) ? c : Color.magenta;

        public bool TryNumber(string key, out float value)
        {
            if (numberMap == null) Index();
            return numberMap.TryGetValue(key, out value);
        }

        public float Number(string key, float fallback = 0) => TryNumber(key, out var v) ? v : fallback;

        /// <summary>Mantıksal değer: JSON'daki true/false sayı (1/0) olarak düzleşir; sıfırdan farklı her sayı true.</summary>
        public bool Bool(string key, bool fallback = false) => TryNumber(key, out var v) ? v != 0 : fallback;

        public bool TryText(string key, out string value)
        {
            if (stringMap == null)
            {
                var list = strings ?? new List<NamedString>();
                stringMap = new Dictionary<string, string>(list.Count);
                foreach (var s in list) stringMap[s.key] = s.value;
            }
            return stringMap.TryGetValue(key, out value);
        }

        /// <summary>Metin değeri; yoksa null. JSON'daki null boş metin olarak düzleşir.</summary>
        public string Text(string key) => TryText(key, out var v) ? v : null;

        /// <summary>“[0]”, “[1]” … ile düzleşmiş metin dizisini ilk eksik öğeye dek okur; hiç öğe yoksa boş dizi.</summary>
        public string[] Texts(string key)
        {
            var list = new List<string>();
            for (int i = 0; TryText(key + "[" + i + "]", out var v); i++) list.Add(v);
            return list.ToArray();
        }
    }
}
