using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>Testlerin seçili kişi kartına bakışı (Ek5-E5a): kart HUD'un alanından, satırların yazısı, tuşu ve hâli kendi alanlarından okunur.</summary>
    static class PersonCardProbe
    {
        public readonly struct Row
        {
            public readonly RaidPersonRowView View; public readonly TMP_Text Label, ValueText, KeyText; public readonly RectTransform Cap; public readonly SteelPartGraphic Line;
            public Row(RaidPersonRowView view)
            {
                View = view; var so = new SerializedObject(view);
                Label = Get<TMP_Text>(so, "label"); ValueText = Get<TMP_Text>(so, "value"); KeyText = Get<TMP_Text>(so, "keyText");
                Cap = Get<SteelPartGraphic>(so, "key").rectTransform; Line = Get<SteelPartGraphic>(so, "strike");
            }
            public string Name => Label.text;
            /// <summary>Sağdaki kısa değer; kapalıysa null.</summary>
            public string Value => ValueText.gameObject.activeSelf ? ValueText.text : null;
            /// <summary>Satırın tuşu; kapalıysa null.</summary>
            public string Key => Cap.gameObject.activeSelf ? KeyText.text : null;
            public bool Struck => Line.gameObject.activeSelf;
            public SteelPartGraphic.PartKind Face => View.Face.Kind;
            public bool Clickable => View.Button.interactable;
            public void Click() => View.Button.onClick.Invoke();
        }

        public static T Get<T>(SerializedObject so, string name) where T : Object { var o = so.FindProperty(name).objectReferenceValue as T; Assert.IsNotNull(o, name + " bağlı"); return o; }
        public static T Get<T>(Object on, string name) where T : Object => Get<T>(new SerializedObject(on), name);
        public static T[] All<T>(Object on, string name) where T : Object
        {
            var p = new SerializedObject(on).FindProperty(name);
            return Enumerable.Range(0, p.arraySize).Select(i => (T)p.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        }

        public static RaidPersonCardView Card(RaidHudView hud) => Get<RaidPersonCardView>(hud, "personCard");
        /// <summary>Kartın açık satırları, yukarıdan aşağı.</summary>
        public static List<Row> Rows(RaidPersonCardView card) => All<RaidPersonRowView>(card, "rows").Where(r => r.gameObject.activeSelf).Select(r => new Row(r)).ToList();

        /// <summary>
        /// Kartın yazıları yerine sığıyor: hiçbir yazı küçülmedi (en az 14 px), satırda ad, tuş ve değer sırayla, birbirine ve kartın kenarına
        /// değmiyor; başlıkta ad tuşun, rol kartın sağ payının solunda. Döndürdüğü: satır satır ölçü.
        /// </summary>
        public static List<string> AssertFits(RaidPersonCardView card, string at)
        {
            var report = new List<string>(); var t = RaidTheme.Active; const string C = "hud.ek5.card.";
            float width = t.Number(C + "widthPx");
            void Natural(TMP_Text text, float px) { Assert.AreEqual(px, text.fontSize, 1e-3f, at + " · küçüldü: " + text.text); Assert.GreaterOrEqual(text.fontSize, 14f, at + " · " + text.text); }
            var person = Get<TMP_Text>(card, "person"); var role = Get<TMP_Text>(card, "role");
            Natural(person, t.Number(C + "name.font[2]")); // "Smoke specialist · RESERVE" yük taşırken binde üç taşar: rol en çok yüzde bir küçülür
            Assert.AreEqual(t.Number(C + "role.font[2]"), role.fontSize, .16f, at + " · rol küçüldü: " + role.text);
            float roleRight = role.rectTransform.anchoredPosition.x + role.GetPreferredValues(role.text).x;
            report.Add($"{at} · {person.text} {person.GetPreferredValues(person.text).x:0.0} | {role.text} → {roleRight:0.0}");
            Assert.LessOrEqual(roleRight, width - t.Number(C + "role.rightPx") + .05f, at + " · rol");
            foreach (var row in Rows(card))
            {
                Natural(row.Label, t.Number(C + "row.name.font[2]"));
                float x = row.Label.rectTransform.anchoredPosition.x + row.Label.GetPreferredValues(row.Name).x, end = ((RectTransform)row.View.transform).rect.width - t.Number(C + "row.value.rightPx");
                if (row.Key != null) { Assert.GreaterOrEqual(row.Cap.anchoredPosition.x, x, at + " · tuş adın üstünde: " + row.Name); x = row.Cap.anchoredPosition.x + row.Cap.rect.width; }
                if (row.Value != null)
                {
                    Natural(row.ValueText, t.Number(C + "row.value.font[2]"));
                    float left = end - row.ValueText.GetPreferredValues(row.Value).x; report.Add($"  {row.Name} [{row.Key}] → {x:0.0} | {row.Value} {left:0.0}");
                    Assert.GreaterOrEqual(left, x + t.Number(C + "row.value.gapPx") - .05f, at + " · değer ada değiyor: " + row.Name + " | " + row.Value);
                }
                else { report.Add($"  {row.Name} [{row.Key}] → {x:0.0}"); Assert.LessOrEqual(x, end + .05f, at + " · satır taşıyor: " + row.Name); }
            }
            return report;
        }
    }
}
