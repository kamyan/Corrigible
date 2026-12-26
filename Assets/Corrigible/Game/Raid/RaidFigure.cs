using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Corrigible.Core;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Tahtadaki insan figürü (SonSalter_InsanFigurleri): kişinin başı, duruşun gövdesi, gövdeye asılı kitleri ve sargısı. Duruş her
    /// eşitlemede durumdan okunur (<see cref="Read"/>); kendi sayacı yoktur, bu yüzden Geri al ve kayıttan dönüşte doğru kalır.
    /// Tur ve düşme <see cref="RaidPiece"/>'ten gelir (<see cref="SetTurn"/>), hamle anının duruşu canlandırmadan (<see cref="Use"/>,
    /// <see cref="SetAct"/>, <see cref="Face"/>).
    /// </summary>
    public sealed class RaidFigure : MonoBehaviour
    {
        /// <summary>Kucaktaki kasa ya da sırttaki arkadaş.</summary>
        public enum Load { None, Crate, Person }
        /// <summary>Hamle anının geçici duruşu: levye indi, halat çekiliyor.</summary>
        public enum Act { None, Strike, Pull }

        [SerializeField] RaidFigureSet set;
        [Tooltip("Kökteki tıklama kutusu; yerini ve ölçüsünü duruş verir.")]
        [SerializeField] BoxCollider pick;
        [Tooltip("Figürün GLB ekseni: harfin GLB_kok'unun yeri (Visual/Tilt/Letter altında, yaw 180, y −0,099).")]
        [SerializeField] Transform root;
        [SerializeField] MeshFilter body, armBandage, head, headBandage;
        [Tooltip("Gövdeye asılan kitlerin yuvaları (en çok üç).")]
        [SerializeField] MeshFilter[] kitSlots = new MeshFilter[3];
        [Tooltip("Tabanın parçaları: sırtta taşınırken gizlenir.")]
        [SerializeField] Renderer[] baseParts = Array.Empty<Renderer>();
        [Tooltip("Hedefe dönüş hızı (derece/sn).")]
        [SerializeField] float turnSpeed = 1400;

        /// <summary>Taşınan duruş yerden bu kadar yukarıda çizilidir: sırtlama ve indirme yayının yerdeki ucu bu kadar aşağıda olur.</summary>
        public const float CarriedLift = 0.55f;

        /// <summary>Tıklama kutusu: ayakta, yatarken (merkez, boyut).</summary>
        static readonly Vector3 StandCenter = new Vector3(0, 0.49f, 0), StandSize = new Vector3(0.44f, 0.98f, 0.44f);
        static readonly Vector3 DownCenter = new Vector3(0, 0.16f, 0), DownSize = new Vector3(0.70f, 0.32f, 0.70f);
        /// <summary>Figürün dinlenirken baktığı dünya yönü: tahtanın kamerası.</summary>
        static readonly Vector3 Front = new Vector3(-1, 0, -1);
        /// <summary>Devrilme ekseni: figür ekranın soluna düşer (yatan duruşun başı da soldadır).</summary>
        static readonly Vector3 FallAxis = new Vector3(1, 0, 1).normalized;

        RaidFigureSet.Body pose;
        string build;
        readonly List<string> kits = new List<string>();
        int held;
        bool dressed, spent, down, hurt, carried;
        Load load;
        Act act;
        float turn, shown;

        /// <summary>Duruşun GLB düğümü (test).</summary>
        public string PoseId => pose?.id;
        public bool Hurt => hurt;

        /// <summary>Birim insan mı: kadro kişisi ya da örnek tahtanın adsız uzmanı; taraf değiştiren de insandır.</summary>
        public static bool Is(Baskin.Unit u) => u != null && u.Class == null && u.Type is Baskin.FieldType or "tek" or "emp" or "ana" or "maden" or "duman";

        /// <summary>Yeteneğin kiti.</summary>
        static string KitFor(string ability) => ability switch
        {
            "sabotaj" => "levye", "emp" => "emp", "kanca" => "kanca", "dinamit" => "dinamit", "duman" => "sis", _ => null,
        };

        /// <summary>Kişiyi giydirir; parça kurulurken bir kez. Ardından <see cref="RaidPiece.Rebind"/> çağrılır (malzemeler değişti).</summary>
        public void Dress(Baskin.Unit u)
        {
            var who = set.PersonOf(u);
            build = who.build;
            kits.Clear();
            foreach (string ability in Baskin.AbilitiesOf(u)) if (KitFor(ability) is string kit) kits.Add(kit);
            body.GetComponent<MeshRenderer>().sharedMaterials = set.MaterialsOf(build, who.skin);
            armBandage.GetComponent<MeshRenderer>().sharedMaterial = set.BuildOf(build).gear;
            var h = set.HeadOf(who.head) ?? set.HeadOf(set.unknown.head);
            head.sharedMesh = h?.mesh;
            headBandage.sharedMesh = h?.bandage;
            held = 0; pose = null; dressed = true;
            Refresh();
        }

        /// <summary>Eşitleme: yük, yara ve sırtta olma durumdan okunur; hamle duruşu biter, figür kameraya döner.</summary>
        public void Read(Baskin.BState B, Baskin.Unit u, int crateCarrier)
        {
            carried = u.Dead && Baskin.CarrierOf(B, u) != null;
            load = u.Carry != 0 ? Load.Person : u.Id == crateCarrier ? Load.Crate : Load.None;
            hurt = u.Hp * 2 <= u.Max;
            act = Act.None;
            // Eldeki kit de durumdan: yeteneği kullanılmamışsa (geri alındı, yeni tur) ilk kit eldedir
            if (!u.Acted) held = 0;
            Face(null);
            Refresh();
        }

        /// <summary>Tur bitti / düştü (<see cref="RaidPiece"/>).</summary>
        public void SetTurn(bool spentNow, bool downNow) { spent = spentNow; down = downNow; Refresh(); }
        public void SetLoad(Load value) { load = value; Refresh(); }
        public void SetCarried(bool on) { carried = on; Refresh(); }
        public void SetHurt(bool on) { hurt = on; Refresh(); }
        public void SetAct(Act value) { act = value; Refresh(); }

        /// <summary>Kullanılan yeteneğin kiti ele geçer; öteki kitler gövdeye asılır.</summary>
        public void Use(string ability)
        {
            int i = kits.IndexOf(KitFor(ability));
            if (i >= 0) { held = i; Refresh(); }
        }

        void Refresh()
        {
            if (!dressed) return;
            string hand = load == Load.None && !down && !carried && held < kits.Count ? kits[held] : null;
            string id = carried ? "sirtta" : down ? "dustu" : load == Load.Person ? "sirtlayan" : load == Load.Crate ? "sandik"
                : act == Act.Strike && hand == "levye" ? "levye_vurus" : act == Act.Pull && hand == "kanca" ? "kanca_ceker"
                : (hand ?? "kitsiz") + (spent ? "_sakin" : "_hazir");
            var next = set.BodyOf(build, id, spent);
            if (next == null) return;
            if (next != pose)
            {
                pose = next;
                body.sharedMesh = pose.mesh;
                armBandage.sharedMesh = pose.armBandage;
                Place(head.transform, "bas");
            }
            Show(armBandage, hurt);
            Show(headBandage, hurt);
            int slot = 0;
            if (!down && !carried)
                foreach (string kit in kits)
                {
                    if (kit == hand || slot >= kitSlots.Length || !(set.KitOf(kit) is RaidFigureSet.Kit k) || !Place(kitSlots[slot].transform, k.anchor)) continue;
                    kitSlots[slot].sharedMesh = k.mesh;
                    Show(kitSlots[slot++], true);
                }
            while (slot < kitSlots.Length) Show(kitSlots[slot++], false);
            foreach (var r in baseParts) if (r != null) r.enabled = !carried;
            if (pick != null) { pick.enabled = !carried; pick.center = down ? DownCenter : StandCenter; pick.size = down ? DownSize : StandSize; }
        }

        static void Show(MeshFilter f, bool on) { if (f != null && f.gameObject.activeSelf != on) f.gameObject.SetActive(on); }

        bool Place(Transform t, string anchor)
        {
            if (!pose.Find(anchor, out var a)) return false;
            t.localPosition = a.position; t.localRotation = a.rotation;
            return true;
        }

        // ---------- Tahtanın sorduğu yerler (dünya) ----------
        /// <summary>Atılanın, kapsülün ya da halatın çıktığı yer; duruşun böyle bir yeri yoksa göğüs.</summary>
        public Vector3 Hand => pose != null && pose.Find("cikis", out var a) ? root.TransformPoint(a.position) : transform.position + Vector3.up * 0.65f;

        /// <summary>Kucaktaki kasanın yeri (tabanının ortası).</summary>
        public Vector3 CrateAt => set.BodyOf(build, "sandik") is RaidFigureSet.Body b && b.Find("yuk", out var a) ? root.TransformPoint(a.position) : transform.position + RaidBoard3D.CarriedLoadAt;

        /// <summary>Kasayı kucağa verir: figürle döner ve devrilir. <paramref name="yaw"/> figür kameraya bakarkenki dünya dönüşü.</summary>
        public void Hold(Transform crate, float yaw)
        {
            crate.SetParent(root, true);
            crate.SetPositionAndRotation(CrateAt, Quaternion.Euler(0, yaw + shown, 0));
        }

        /// <summary>Sırtta taşınan kişinin parçasının kökü: iki yapının omuz farkı kadar kayar.</summary>
        public Vector3 BackAt => set.BodyOf(build, "sirtlayan") is RaidFigureSet.Body b && b.Find("sirtta", out var a) ? transform.position + root.TransformVector(a.position) : transform.position;

        // ---------- Hareket ----------
        /// <summary>Figür tabanında dünyanın o yatay yönüne döner; null: yeniden kameraya.</summary>
        public void Face(Vector3? direction)
        {
            if (!(direction is Vector3 d)) { turn = 0; return; }
            d.y = 0;
            if (d.sqrMagnitude > 1e-4f) turn = Vector3.SignedAngle(Front, d, Vector3.up);
        }

        /// <summary>Figür döneceği yöne vardı (<see cref="Hand"/> yerinde).</summary>
        public bool Settled => shown == turn;

        void Update()
        {
            if (shown == turn) return;
            shown = Mathf.MoveTowardsAngle(shown, turn, turnSpeed * Time.deltaTime);
            root.localRotation = Quaternion.Euler(0, 180 + shown, 0);
        }

        /// <summary>
        /// Düşüş: figür tabanında ekranın soluna devrilir, yere varırken yatan duruşa geçer ve hafifçe ezilip yerine oturur.
        /// <paramref name="alive"/> false olunca bırakır (tahta yeniden kuruldu). <paramref name="landed"/>: yatan duruşa geçerken (elindeki kasa kalkar).
        /// </summary>
        public IEnumerator Fall(RaidPiece piece, Func<bool> alive, Action landed = null, float seconds = 0.30f)
        {
            var pivot = piece.FallBody;
            var rest = pivot.localRotation;
            for (float t = 0; t < 1; t += Time.deltaTime / (seconds * 0.62f))
            {
                if (!alive()) yield break;
                pivot.localRotation = Quaternion.AngleAxis(58 * t * t, FallAxis) * rest;
                yield return null;
            }
            if (!alive()) yield break;
            pivot.localRotation = rest;
            landed?.Invoke();
            SetHurt(true);
            piece.SetDown(true);
            for (float t = 0; t < 1; t += Time.deltaTime / (seconds * 0.38f))
            {
                if (!alive()) yield break;
                float k = 1 - t;
                root.localScale = new Vector3(1 + 0.05f * k, 1 - 0.16f * k, 1 + 0.05f * k);
                yield return null;
            }
            if (alive()) root.localScale = Vector3.one;
        }
    }
}
