using System;
using System.Collections.Generic;
using System.Linq;
using Corrigible.Core;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Saha günlüğünün satırları (Ek5-E9; PROMPT_rev6_ek5.md §3.7–3.8, kurulum Docs/UI_Rev6/uygulama_ek5/raporlar/E/metin_karari.md §4). Makine evresinde en
    /// çok üç satır: şimdi oynayan, en son biten, sıradaki (Ek5-V214). Oyuncunun sırasında bütün kayıt (Ek5-V215). Yalnız okur: Core'un efekt listesini
    /// sırayla alır (<see cref="Play"/>), tahtayı ve kaydı yazmaz. Vuruşun hasarı, efekti oynayınca yazılır.
    /// </summary>
    public static class RaidFieldLogText
    {
        public enum Step { Waiting, Now, Done, Cancelled }

        /// <summary>Evrenin bir makinesi. Cancelled: oynamadan düştü ya da niyeti silindi (EMP, yakalanma). Cut: sırası geldi, atışı kesildi (sis, bulut, su,
        /// tahtanın dışı).</summary>
        public sealed class Machine
        {
            public int Unit, Order;
            public string Name, Target;
            public Step Step;
            public bool Cut;
            /// <summary>Vuruşun hasarı ve <see cref="Baskin.BState.FxList"/>'teki yeri (−1: hasar yok); Struck: o efekt oynandı.</summary>
            public int Damage, DamageAt = -1;
            public bool Struck;
            /// <summary>Telsiz satırı (SonSalter_TelsizKonusmalari §5): niyetin türü ve hedefi, büyük harfle (“İSTASYON C1”, “NELL”, “F5”).</summary>
            public string Kind, Aimed;
        }

        /// <summary>Günlükte makinenin adı (Ek5-V163): üç tür kısa, öbürleri oyundaki adıyla; sızmacı kendi adıyla.</summary>
        public static string NameOf(Baskin.Unit u) => Baskin.IsTurncoat(u) ? DeskText.Upper(FacilityMoveText.Who(u)) : u.Type switch
        {
            "dron" => Loc.T("DRON"), "bakim" => Loc.T("ROBOT"), "havan" => Loc.T("HAVAN"), _ => DeskText.Upper(Baskin.UnitTypes[u.Type].Name),
        };

        /// <summary>Evrenin başında makineler, oynama sırasıyla. <paramref name="roster"/> oyuncunun turunun başındaki niyetler: o turda düşen ya da
        /// yakalanan da sırasında "iptal" durur.</summary>
        public static List<Machine> Open(Baskin.BState B, IEnumerable<Baskin.IntentView> roster)
        {
            var planned = roster.ToDictionary(i => i.Unit, i => i.Order);
            foreach (var u in B.Units) if (u.Side == 'e' && Baskin.OnBoard(u) && u.Order > 0) planned[u.Id] = u.Order;
            return B.Units.Where(u => planned.ContainsKey(u.Id)).Select(u => new Machine
            {
                Unit = u.Id, Order = planned[u.Id], Name = NameOf(u),
                Step = u.Side == 'e' && Baskin.OnBoard(u) && u.Intent != null ? Step.Waiting : Step.Cancelled,
            }).OrderBy(m => m.Order).ToList();
        }

        /// <summary>Canlandırılan efekt (<paramref name="index"/>, bütün listedeki yeri). <paramref name="before"/>: evreden önceki tahta, canlandırmayla ilerler.</summary>
        public static void Play(List<Machine> machines, IReadOnlyList<Baskin.Fx> fx, int index, Baskin.BState before, Func<int, int, string> cell)
        {
            var f = fx[index];
            var mine = machines.FirstOrDefault(m => m.Unit == f.Unit);
            if (f.K == "attack" || f.K == "flooded")
            {
                if (mine == null) return;
                foreach (var m in machines)
                    if (m.Step == Step.Now) m.Step = Step.Done;
                    else if (m.Step == Step.Waiting && m.Order < mine.Order) m.Step = Step.Cancelled;
                mine.Step = Step.Now;
                Aim(mine, fx, index, before, cell);
            }
            else if ((f.K == "die" || f.K == "fall") && mine?.Step == Step.Waiting) mine.Step = Step.Cancelled;
            foreach (var m in machines) if (m.DamageAt == index) m.Struck = true;
        }

        /// <summary>Makinelerin sırası bitti: şimdi oynayan ve sıradaki kalmaz.</summary>
        public static void Close(List<Machine> machines)
        {
            foreach (var m in machines) m.Step = m.Step == Step.Now ? Step.Done : m.Step == Step.Waiting ? Step.Cancelled : m.Step;
        }

        static void Aim(Machine m, IReadOnlyList<Baskin.Fx> fx, int index, Baskin.BState B, Func<int, int, string> cell)
        {
            var shot = fx[index];
            var next = index + 1 < fx.Count ? fx[index + 1] : null;
            var unit = B.Units.First(u => u.Id == m.Unit);
            string kind = unit.Intent?.Kind;
            m.Cut = shot.K == "flooded" || next != null && next.Unit == m.Unit && (next.K == "smoked" || next.K == "clouded");
            if (m.Cut) return;
            // Telsizin hedefi: karedeki birim ya da kare; vuruşta aşağıda kesinleşir
            string atCell = cell(shot.X, shot.Y);
            var there = Baskin.UnitAt(B, shot.X, shot.Y);
            m.Kind = kind;
            m.Aimed = there != null && there.Id != m.Unit ? RaidRadioText.Upper(there) : atCell;
            // Vurmayan niyet adıyla yazılır; karesindeki yine de yaralandıysa (çoğaltmayı bedeniyle engelleyen) vuruş gibi
            bool struck = next != null && Lands(next) && next.X == shot.X && next.Y == shot.Y;
            if (!RaidInspectText.Strikes(kind) && !struck) { m.Target = RaidInspectText.IntentName(kind); return; }

            // Hamlenin efektleri: sonraki makineye ya da evrenin öbür adımlarına (uyanma, dalga, bölge olayı) kadar
            int end = index + 1;
            while (end < fx.Count && !(fx[end].K is "attack" or "flooded" or "spawn" or "wave" or "ev")) end++;
            bool area = kind is "blast" or "flame" or "emp";
            int at = -1;
            if (area)
            {
                // Alan vuruşu: tek kişiye değdiyse onun adı, yoksa niyetin adı. Uyanmayı bedeniyle engelleyenin hasarı son makinenin ardından gelir: alanın dışı sayılmaz
                bool Reaches(Baskin.Fx f) => kind != "flame" ? Math.Abs(f.X - shot.X) + Math.Abs(f.Y - shot.Y) <= 1
                    : f.X >= Math.Min(unit.X, shot.X) && f.X <= Math.Max(unit.X, shot.X) && f.Y >= Math.Min(unit.Y, shot.Y) && f.Y <= Math.Max(unit.Y, shot.Y);
                var hurt = Enumerable.Range(index + 1, end - index - 1).Where(i => Lands(fx[i]) && Reaches(fx[i]) && B.Units.Any(u => u.Id == fx[i].Unit && u.Side == 'p')).ToList();
                if (hurt.Select(i => fx[i].Unit).Distinct().Count() != 1) { m.Target = RaidInspectText.IntentName(kind); return; }
                at = hurt[0];
            }
            else
            {
                // Tahtanın dışına dönük atışın karesi makinenin kendisidir
                if (shot.X == unit.X && shot.Y == unit.Y) { m.Cut = true; return; }
                for (int i = index + 1; i < end && at < 0; i++) if (Lands(fx[i]) && fx[i].X == shot.X && fx[i].Y == shot.Y) at = i;
            }

            var victim = at >= 0 ? B.Units.FirstOrDefault(u => u.Id == fx[at].Unit) : Baskin.UnitAt(B, shot.X, shot.Y);
            var thing = B.Cells[shot.Y, shot.X].O;
            m.Target = victim != null ? victim.Side == 'p' ? FacilityMoveText.Who(victim) : NameOf(victim)
                : thing == null ? B.Cells[shot.Y, shot.X].T == "wall" ? Loc.T("Duvar") : cell(shot.X, shot.Y) : Baskin.IsLoot(B) && Baskin.IsTarget(thing.K) ? Loc.T("İkmal kasası") : Loc.T(Baskin.ObjNames[thing.K]);
            m.Aimed = victim != null ? RaidRadioText.Upper(victim) : thing == null && B.Cells[shot.Y, shot.X].T != "wall" ? atCell
                : Loc.F("{0} {1}", DeskText.Upper(thing?.K == Baskin.StationKind ? Loc.T("İstasyon") : m.Target), atCell);
            // Aynı darbenin efektleri art arda gelir: gevreme, buz, plaka, hasar
            for (int i = at; i >= 0 && i < end && Lands(fx[i]) && fx[i].Unit == fx[at].Unit; i++)
                if (fx[i].K == "dmg") { m.DamageAt = i; m.Damage = fx[i].N; break; }
        }

        static bool Lands(Baskin.Fx f) => f.K is "brittle" or "ice" or "plate" or "dmg";

        /// <summary>Makine evresinin satırları: şimdi oynayan, en son biten, sıradaki; olmayanı yazılmaz.</summary>
        public static RaidFieldLogModel Phase(IReadOnlyList<Machine> machines)
        {
            var now = machines.FirstOrDefault(m => m.Step == Step.Now);
            var next = machines.FirstOrDefault(m => m.Step == Step.Waiting);
            int turn = now?.Order ?? next?.Order ?? int.MaxValue;
            var done = machines.LastOrDefault(m => m.Order < turn && (m.Step == Step.Done || m.Step == Step.Cancelled));
            var lines = new List<RaidFieldLogLine>();
            if (now != null) lines.Add(new RaidFieldLogLine { Text = Line(now), Tone = RaidFieldLogTone.Now });
            if (done != null) lines.Add(new RaidFieldLogLine { Text = Line(done), Tone = RaidFieldLogTone.Done });
            if (next != null) lines.Add(new RaidFieldLogLine { Text = Line(next), Tone = RaidFieldLogTone.Next });
            return new RaidFieldLogModel { Lines = lines.ToArray() };
        }

        public static string Line(Machine m) =>
            m.Step == Step.Waiting ? Loc.F("{0} · {1} · sırada", m.Order, m.Name)
            : m.Step == Step.Cancelled || m.Cut ? Loc.F("{0} · {1} · iptal", m.Order, m.Name)
            : m.Struck ? Loc.F("{0} · {1} → {2} −{3}", m.Order, m.Name, m.Target, m.Damage)
            : Loc.F("{0} · {1} → {2}", m.Order, m.Name, m.Target);

        /// <summary>Bütün kayıt, en yenisi altta.</summary>
        public static RaidFieldLogModel Record(IEnumerable<RaidLogModel> log, int turn) => new RaidFieldLogModel
        {
            Record = true,
            Lines = log.Select(l => new RaidFieldLogLine
            {
                Text = l.Text, Tone = l.Kind == "ai" ? RaidFieldLogTone.Ai : Math.Max(1, l.Turn) == turn ? RaidFieldLogTone.Turn : RaidFieldLogTone.Old,
            }).ToArray(),
        };
    }
}
