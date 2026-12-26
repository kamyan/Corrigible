using System.Linq;
using Corrigible.Core;
using UnityEngine;

namespace Corrigible.Desk.Bridge
{
    /// <summary>
    /// Panodaki işaretin yeri (ilk saatler planı, aşama 4): <see cref="CueSpot"/>'un bugünkü çizimdeki karşılığı. Yalnız okur; kart ve yuvalar her
    /// çizimde yer değiştirdiği için yer saklanmaz, her karede sorulur.
    /// </summary>
    public static class BoardCue
    {
        /// <summary>Çerçevenin hedefin yüzünden uzaklığı: hedefin tam üstünde (uzak durursa yandan bakınca kayar), sırası <see cref="Target.Order"/>'dan.</summary>
        const float Lift = 0.001f, PageLift = 0.003f;

        public struct Target
        {
            public Vector3 Centre;
            public Quaternion Rotation;
            public Vector2 SizeMm;
            /// <summary>20 saniyede titreyen parça; yoksa (boş yuva) çerçevenin kendisi titrer.</summary>
            public Transform Shake;
            /// <summary>Yerin amber dolgusu (<c>deskCue.boardFill.*</c>; 0: yalnız çerçeve) ve kenarın ekran pikseli.</summary>
            public float Fill, FramePx;
            /// <summary>Çerçevenin tuval sırası: üstünde durduğu karttan sonra.</summary>
            public int Order;
        }

        /// <summary>İşaretin çerçevesi gezen spotlar.</summary>
        public static bool Moves(CueSpot spot) => spot >= CueSpot.ArmorSlot && spot <= CueSpot.DevelopSlot || spot == CueSpot.TracedPerson;

        /// <summary>
        /// Başlamamış emrin konmayı bekleyen ilk malzemesi; eksiklerden biri depoda yetmiyorsa null (o emir tamamlanamaz: işaret formda kalır).
        /// </summary>
        public static string MissingMaterial(Simulation sim)
        {
            var order = sim?.Board?.Orders.FirstOrDefault(o => !o.Started);
            var recipe = order == null ? null : sim.BoardRecipes.FirstOrDefault(r => r.Id == order.RecipeId);
            if (recipe == null) return null;
            string first = null;
            foreach (var i in recipe.Inputs)
            {
                int need = i.Quantity - order.Reserves.Where(r => r.Kind == i.Kind).Sum(r => r.Quantity);
                if (need <= 0) continue;
                if (sim.BoardMaterialFree(i.Kind) < need) return null;
                first ??= i.Kind;
            }
            return first;
        }

        /// <summary>Zırh tarifinin defterdeki yeri; defterde yoksa −1.</summary>
        public static int ArmorRecipe(RecipeBookView book)
        {
            if (book == null) return -1;
            for (int i = 0; i < book.Recipes.Count; i++) if (book.Recipes[i] != null && book.Recipes[i].Id == DeskJobFinder.Armor) return i;
            return -1;
        }

        /// <summary>Spotun panodaki yeri; o an çizilmiyorsa false.</summary>
        public static bool Find(CueSpot spot, Simulation sim, BoardView3D view, out Target t)
        {
            if (!Seek(spot, sim, view, out t)) return false;
            var theme = SiginakTheme.Active;
            if (theme == null) return true;
            string fill = spot switch { CueSpot.ArmorSlot => "armourSlot", CueSpot.Material => "material", CueSpot.WatchPocket => "watchPocket", CueSpot.DevelopSlot => "trainingSlot", _ => null };
            t.Fill = fill != null ? theme.NumberOf("deskCue.boardFill." + fill) : 0;
            t.FramePx = spot == CueSpot.Material ? theme.NumberOf("deskCue.materialFramePx", 5) : theme.NumberOf("deskCue.boardFramePx", 4);
            return true;
        }

        static bool Seek(CueSpot spot, Simulation sim, BoardView3D view, out Target t)
        {
            t = default;
            if (sim?.Board == null || view == null) return false;
            switch (spot)
            {
                case CueSpot.ArmorSlot:
                {
                    var raider = DeskJobFinder.BareRaider(sim);
                    if (raider == null || view.TopRow == null) return false;
                    int at = BoardLayout.SlotIndexOfJob(raider.Job) * KitPaperLayout.MaxRows + sim.Board.Equipment.Count(e => e.OwnerId == raider.Id);
                    var slots = view.TopRow.EmptySlots;
                    if (at < 0 || at >= slots.Length || slots[at] == null) return false;
                    t = On(view, slots[at].transform.position, BoardLayout.ItemChipSizeMm, null);
                    return true;
                }
                case CueSpot.Plate:
                    return Card(view, DeskJobFinder.FreeArmor(sim)?.Id, BoardLayout.ItemChipSizeMm, out t);
                case CueSpot.Material:
                    return Card(view, MissingMaterial(sim), BoardLayout.MaterialSizeMm, out t);
                case CueSpot.WatchPocket:
                {
                    // Cebin tamamı değil kartın gireceği yer: dersin kutuları altında açık kalır
                    t = On(view, view.transform.TransformPoint(BoardLayout.MmToLocal(BoardLayout.CardCentre(BoardLayout.WatchJob), BoardLayout.PaperZ)), BoardLayout.PersonSizeMm, null);
                    return true;
                }
                case CueSpot.DevelopSlot:
                {
                    int track = DeskJobFinder.FreeTrack(sim);
                    var slots = view.DevelopBand != null ? view.DevelopBand.Slots : null;
                    if (track < 0 || slots == null || track >= slots.Length || slots[track] == null || slots[track].EmptyPlace == null) return false;
                    t = On(view, slots[track].EmptyPlace.transform.position, BoardLayout.PersonSizeMm, null);
                    return true;
                }
                case CueSpot.Book:
                    return Box(view, view.Book != null ? view.Book.ClosedHit : null, view.Book != null ? view.Book.Root : null, out t);
                case CueSpot.Recipe:
                {
                    int at = ArmorRecipe(view.Book);
                    var page = at < 0 ? null : at % 2 == 0 ? view.Book.PageLeft : view.Book.PageRight;
                    return page != null && page.BoxEdge != null && page.isActiveAndEnabled && Page(page.BoxEdge.rectTransform, out t);
                }
                case CueSpot.TracedPerson:
                {
                    var person = DeskJobFinder.Traced(sim);
                    if (person == null) return false;
                    if (person.Job != "rest") return Card(view, person.Id, BoardLayout.PersonSizeMm, out t);
                    // Destedeki kart üst üste durur: deste yanar
                    var r = BoardLayout.Bosta;
                    t = On(view, view.transform.TransformPoint(BoardLayout.MmToLocal(r.center, BoardLayout.PaperZ)), r.size, null);
                    return true;
                }
                default: return false;
            }
        }

        static bool Card(BoardView3D view, string id, Vector2 sizeMm, out Target t)
        {
            t = default;
            var card = view.CardFor(id);
            if (card == null || !card.isActiveAndEnabled) return false;
            t = On(view, card.transform.position, sizeMm, card.transform);
            return true;
        }

        static Target On(BoardView3D view, Vector3 centre, Vector2 sizeMm, Transform shake) => new Target
        {
            Centre = centre - view.transform.forward * Lift, Rotation = view.transform.rotation, SizeMm = sizeMm, Shake = shake,
            Order = BoardCardView.DrawOrder(view.transform.InverseTransformPoint(centre).z - Lift) + 1,
        };

        /// <summary>Kancadaki defter: kutunun panonun yüzüne düşen dikdörtgeni, en öndeki köşesinin önünde.</summary>
        static bool Box(BoardView3D view, BoxCollider box, Transform shake, out Target t)
        {
            t = default;
            if (box == null) return false;
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var corner = box.center + Vector3.Scale(box.size, new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2 & 1) - 0.5f));
                var p = view.transform.InverseTransformPoint(box.transform.TransformPoint(corner));
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
            }
            var front = new Vector3((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z);
            t = On(view, view.transform.TransformPoint(front), new Vector2(hi.x - lo.x, hi.y - lo.y) * 1000, shake);
            return true;
        }

        static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>Açık defterin sayfasındaki kutu (sayfa panonun 1 m önündedir: çerçeve sayfanın düzleminde).</summary>
        static bool Page(RectTransform rect, out Target t)
        {
            rect.GetWorldCorners(Corners);
            t = new Target
            {
                Centre = (Corners[0] + Corners[2]) / 2 - rect.forward * PageLift, Rotation = rect.rotation,
                SizeMm = new Vector2(Vector3.Distance(Corners[0], Corners[3]), Vector3.Distance(Corners[0], Corners[1])) * 1000 + Vector2.one * 4,
            };
            return true;
        }
    }
}
