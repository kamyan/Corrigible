using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// KURALLAR kartının BU ODADA sayfası (Ek5-I6a; Ek5-S117 (b), Ek5-S118 (a)): bölgenin özelliği ve tehdidi, tahtada duran makineler, akılda tutulacaklar.
    /// Yalnız o tahtada doğru olan cümle yazılır; koşullar Core'un public okumalarındandır. Tahtayı okur, değiştirmez; UnityEngine kullanmaz.
    /// </summary>
    public static class RaidRoomRulesText
    {
        /// <summary>Savunma tahtasında işlemeyen bölge özellikleri (<c>Baskin.DefenseBoard</c>; Ek5-V419): uyanma, başlangıç makinesi ve hedef dolap yok.</summary>
        static readonly HashSet<string> AttackOnly = new HashSet<string> { "guvenli", "takviye", "zirhli", "fabrika", "sis" };

        /// <summary>İşaretli kareleri turun sonunda işlemeyen olaylar (<c>Baskin.EventEnd</c>'de adımları yok): bant, su, soğuk koridor ve Katar'ın kenarı.</summary>
        static readonly HashSet<string> NoTurnEnd = new HashSet<string> { "yuruyenyol", "bolme", "koridor", "katar" };

        /// <summary>Sayfanın bölümleri, yukarıdan aşağı; boş bölüm yazılmaz.</summary>
        /// <param name="board">Baskının tahtası (bölge, görev, dalgalar, olay).</param>
        /// <param name="shown">Ekrandaki tahta: makine evresinde henüz oynamamış hamleler görünmez.</param>
        /// <param name="guide">Baskında rehber sürüyor.</param>
        public static RaidRoomRuleGroup[] Groups(Baskin.BState board, Baskin.BState shown, bool guide) => new[]
        {
            new RaidRoomRuleGroup { Head = Loc.T("BÖLGE"), Rows = Region(board).ToArray() },
            new RaidRoomRuleGroup { Head = Loc.T("MAKİNELER"), Rows = Machines(shown).Select(m => Row(RaidRoomRuleIcon.Machine, m)).ToArray() },
            new RaidRoomRuleGroup { Head = Loc.T("AKLINDA TUT"), Rows = Lessons(board, shown, guide).Select(l => Row(RaidRoomRuleIcon.Lesson, l)).ToArray() },
        }.Where(g => g.Rows.Length > 0).ToArray();

        static RaidRoomRule Row(RaidRoomRuleIcon icon, string text) => new RaidRoomRule { Icon = icon, Text = text };

        static IEnumerable<RaidRoomRule> Region(Baskin.BState B)
        {
            var p = B.Params;
            string trait = p?.Traits?.FirstOrDefault(Baskin.RegionTraits.ContainsKey);
            if (trait == null) yield break;
            bool defense = Baskin.IsDefense(B);
            if (!(defense && AttackOnly.Contains(trait)) && !Undone(B, trait))
                yield return Row(RaidRoomRuleIcon.Region, Loc.F("{0}: {1}", Loc.T(Baskin.RegionTraits[trait].Name), Loc.T(Baskin.RegionTraits[trait].Desc)));
            if (defense)
            {
                // Dalgaların hepsi aynı boydadır (Baskin.DefenseSchedule)
                var wave = Baskin.DefenseWaves(B).FirstOrDefault();
                if (wave != null) yield return Row(RaidRoomRuleIcon.Threat, Loc.F("Tehdit {0}: her dalgada {1} makine.", p.Tier, wave.Count));
            }
            else if (!BrokenBefore(B, "anten") && !(p.Tier >= 3 && NoCabinetLeft(B))) yield return Row(RaidRoomRuleIcon.Threat, RaidDataSource.TierText(p.Tier));
        }

        /// <summary>Önceki baskınların kalıcı izleri (<see cref="FacilityMarks"/>) özelliğin odaya eklediğini geri aldı: cümlesi bu tahtada doğru değil. Kopya dolabı
        /// ve soğutma ünitesinin cümlesi sayı söyler, ilk iz yeter; "fazladan duvar" üç karedir (<c>Baskin.ApplyRegionTraits</c>). Kırık anten başlangıçtan bir
        /// makine, kırık vana sunucu görevinde hedef dolabın canını eksiltir (<see cref="RaidChain.Setup"/>).</summary>
        static bool Undone(Baskin.BState B, string trait) => trait switch
        {
            "fabrika" => Gone(B, FacilityMarks.Spawner) > 0,
            "sogutma" => Gone(B, FacilityMarks.Cool) > 0,
            "dar" => Gone(B, FacilityMarks.Wall) >= 3,
            "takviye" => BrokenBefore(B, "anten"),
            "zirhli" => BrokenBefore(B, "vana") && B.Params.MissionKind != "loot",
            _ => false,
        };

        /// <summary>Odanın bu türden izlerinin sayısı: önceki baskınlarda kırıldığı için bu tahtaya konmayan parçalar.</summary>
        static int Gone(Baskin.BState B, string kind) => FacilityMarks.Of(B.Params.Marks, B.Room?.Id).Count(m => m.Kind == kind);

        /// <summary>Odanın donanımı önceki bir baskında kırıldı; etkisi yalnız saldırı odasının kurulumuna işler (<see cref="RaidChain.MarkedDevices"/>).</summary>
        static bool BrokenBefore(Baskin.BState B, string device) => !Baskin.IsDefense(B) && B.Room?.Device == device && Gone(B, FacilityMarks.Device) > 0;

        /// <summary>Plandaki kopya dolaplarının hepsi önceki baskınlarda kırıldı: hiçbir makine uyanmaz (<c>Baskin.PlaceSpawns</c>).</summary>
        static bool NoCabinetLeft(Baskin.BState B)
        {
            int gone = Gone(B, FacilityMarks.Spawner);
            return gone > 0 && gone >= B.Room.PlanCells(B.Params.Tier, !string.IsNullOrEmpty(B.Params.Event)).Cast<Baskin.Cell>().Count(c => c.O?.K == "spawner");
        }

        /// <summary>Tahtada duran makinelerin türleri, <see cref="Baskin.UnitTypes"/> sırasıyla, tür başına bir satır. Dönmüş uzman, tutsak ve henüz gelmemiş
        /// makine (dalga, uyanacak) yazılmaz.</summary>
        static IEnumerable<string> Machines(Baskin.BState shown)
        {
            var here = new HashSet<string>(Baskin.Alive(shown, 'e').Where(u => !Baskin.IsTurncoat(u) && !Baskin.IsCaptive(u)).Select(u => u.Type));
            return Baskin.UnitTypes.Where(t => here.Contains(t.Key)).Select(t => Loc.F("{0} · {1}", t.Value.Name, t.Value.Desc));
        }

        static IEnumerable<string> Lessons(Baskin.BState B, Baskin.BState shown, bool guide)
        {
            bool attack = !Baskin.IsDefense(B), early = attack && !shown.Escape;
            yield return Loc.T("Önce niyeti oku: hangi makine nereye vuracak. Hamleni ona göre yap.");
            yield return Loc.T("Yürümeden önce önizlemedeki uyarıyı oku.");
            yield return Loc.T("Canı biten uzman yere düşer, kartı kapanır.");
            yield return Loc.T("Tur sınırı yok. Üç telsiz istasyonu da yıkılırsa ya da bütün uzmanlar düşerse baskın kaybedilir.");
            if (attack && B.SpawnPerTurn > 0 && CanWake(shown)) yield return Loc.T("Uyanma karesinin üstünde durmak şart değil; uzak durmak da bir çare.");
            if (early && DeviceStands(shown) && shown.Units.Any(u => Baskin.HasAbility(u, "sabotaj") && Baskin.IsSpecialist(u) && Baskin.OnBoard(u)))
                yield return Loc.T("Levye taşıyan kişi yol üstündeki donanımı sabote edebilir; hedefe varmadan bak.");
            if (B.Ev != null && !NoTurnEnd.Contains(B.Ev.Id))
                yield return Loc.T("Olayın işaretli kareleri turun sonunda işleyebilir; zamanı karenin kartında yazar.");
            // Öğretici baskında rehber her hamleyi gösterir, girdi kapısı yalnız onu işletir (Ö-K2): SONRAKİ ile geçilecek yetenek adımı yok
            if (guide) yield return B.Params?.Tutorial == true ? Loc.T("Rehber her hamleyi tek tek gösterir; yalnız işaretli hamle işler.")
                : Loc.T("Rehber yetenek istiyor ama hedef yoksa SONRAKİ ile geç.");
        }

        /// <summary>Bu tahtada daha makine uyanabilir: işaretli uyanma karesi ya da ayakta kopya dolabı var (<c>Baskin.PlaceSpawns</c>). BÖLGE'nin cümleleri odanın
        /// baskın başındaki hâlini anlatır; dersler şimdiki tahtayı.</summary>
        static bool CanWake(Baskin.BState B)
        {
            if (B.Spawns.Count > 0) return true;
            foreach (var c in B.Cells) if (c.O?.K == "spawner") return true;
            return false;
        }

        static bool DeviceStands(Baskin.BState B)
        {
            foreach (var c in B.Cells) if (c.O != null && Baskin.IsDevice(c.O.K)) return true;
            return false;
        }
    }
}
