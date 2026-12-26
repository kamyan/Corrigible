using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Corrigible.Desk.Tests
{
    /// <summary>Testlerin seçili kişi kartına bakışı: kart HUD'un alanından, hamle kutularının yazısı ve hâli kendi alanlarından okunur.</summary>
    static class PersonCardProbe
    {
        public readonly struct Row
        {
            public readonly RaidPersonRowView View; public readonly TMP_Text Label, ValueText; public readonly SteelPlateGraphic Line; public readonly UnityEngine.UI.Image Icon;
            public Row(RaidPersonRowView view)
            {
                View = view; var so = new SerializedObject(view);
                Label = Get<TMP_Text>(so, "label"); ValueText = Get<TMP_Text>(so, "value"); Line = Get<SteelPlateGraphic>(so, "strike"); Icon = Get<UnityEngine.UI.Image>(so, "icon");
            }
            /// <summary>Kutudaki ad; iki satıra bölünmüşse boşlukla birleşik.</summary>
            public string Name => System.Text.RegularExpressions.Regex.Replace(Label.text, "<[^>]*>", "").Replace('\n', ' ');
            public bool TwoLines => Label.text.Contains("\n");
            /// <summary>Köşedeki sayı; kapalıysa null.</summary>
            public string Value => ValueText.gameObject.activeSelf ? ValueText.text : null;
            public bool Struck => Line.gameObject.activeSelf;
            public SteelPlateGraphic Face => View.Face;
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
        /// <summary>Kartın açık kutuları, soldan sağa, sonra alt satır.</summary>
        public static List<Row> Rows(RaidPersonCardView card) => All<RaidPersonRowView>(card, "rows").Where(r => r.gameObject.activeSelf).Select(r => new Row(r)).ToList();

        /// <summary>
        /// Kartın yazıları yerine sığıyor: kutunun adı tek satırda en az 12,5 px, iki satırda satır başına 80 px'i geçmiyor; köşedeki sayı kutunun
        /// içinde; ad sayılara değmiyor, rol kartın sağ payının solunda. Döndürdüğü: kutu kutu ölçü.
        /// </summary>
        public static List<string> AssertFits(RaidPersonCardView card, string at)
        {
            var report = new List<string>(); var t = RaidTheme.Active; const string C = "hud.ek5.card.", B = C + "box.";
            float width = card.Panel.sizeDelta.x;
            var person = Get<TMP_Text>(card, "person"); var role = Get<TMP_Text>(card, "role"); var move = Get<UnityEngine.UI.Image>(card, "moveIcon"); var power = Get<UnityEngine.UI.Image>(card, "powerIcon");
            float right = width - t.Number(C + "stats.rightPx");
            foreach (var icon in new[] { move, power }) if (icon.gameObject.activeSelf) right = Mathf.Min(right, icon.rectTransform.anchoredPosition.x);
            float nameRight = person.rectTransform.anchoredPosition.x + person.GetPreferredValues(person.text).x, roleRight = role.rectTransform.anchoredPosition.x + role.GetPreferredValues(role.text).x;
            report.Add($"{at} · {person.text} {person.fontSize:0.0} px → {nameRight:0.0} | {role.text} {role.fontSize:0.0} px → {roleRight:0.0}");
            Assert.LessOrEqual(nameRight, right + .05f, at + " · ad sayılara değiyor: " + person.text); Assert.GreaterOrEqual(person.fontSize, 18f, at + " · ad küçüldü: " + person.text);
            Assert.LessOrEqual(roleRight, width - t.Number(C + "role.rightPx") + .05f, at + " · rol"); Assert.GreaterOrEqual(role.fontSize, 12f, at + " · rol küçüldü: " + role.text);
            float most = t.Number(B + "label.maxPx"), least = t.Number(B + "label.minFontPx");
            foreach (var row in Rows(card))
            {
                float wide = row.Label.GetPreferredValues(row.Label.text).x;
                report.Add($"  {row.Name} [{row.Value}] {row.Label.fontSize:0.0} px, {wide:0.0}" + (row.TwoLines ? " · iki satır" : ""));
                Assert.LessOrEqual(wide, most + .5f, at + " · ad kutudan taşıyor: " + row.Name);
                Assert.GreaterOrEqual(row.Label.fontSize, (row.TwoLines ? 10f : least) - 1e-3f, at + " · ad küçüldü: " + row.Name);
                if (row.Value != null) Assert.LessOrEqual(row.ValueText.GetPreferredValues(row.Value).x, t.Number(B + "sizePx[0]") - 2 * t.Number(B + "value.rightPx"), at + " · sayı: " + row.Value);
            }
            return report;
        }
    }
}
