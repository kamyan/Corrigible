using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Baskın tahtasındaki 3D parça (dolap ya da birim): can pipleri, sıra/şüphe rozetleri, seçim halkası, vuruş parlaması.
    /// Görsel kısmı <see cref="body"/> altındadır; tahta konumu kökün <c>transform.position</c>'ıdır.
    /// </summary>
    public sealed class RaidPiece : MonoBehaviour
    {
        [Tooltip("Canlandırılan gövde (sallanma, hamle, düşme). Boşsa kök kullanılır.")]
        [SerializeField] Transform body;
        [Tooltip("Parlama ve soluklaşma uygulanan renderer'lar.")]
        [SerializeField] Renderer[] tinted = new Renderer[0];
        [SerializeField] TMP_Text hp;
        [SerializeField] TMP_Text order;
        [SerializeField] TMP_Text flag;
        [SerializeField] GameObject selectRing;
        [Tooltip("Uzman piyonu: tur sonunda harf Y'de 180° arkasını döner.")]
        [SerializeField] bool standee;
        [SerializeField] TMP_Text stateLabel;
        [Tooltip("Tur bitince açılan işaret (piyonun altlığındaki ✓ etiketi); düşünce kapanır.")]
        [SerializeField] GameObject spentMark;
        [SerializeField] Color spentTint = new Color(0.46f, 0.42f, 0.35f);
        [Tooltip("Tur bitince boyanan renderer'ların spentTint'e karışma oranı (1 = tam renk).")]
        [Range(0, 1)] [SerializeField] float spentBlend = 0.35f;
        [Tooltip("Düşünce gövdenin yerel dönüşü (derece).")]
        [SerializeField] Vector3 downEuler = new Vector3(85, 0, 0);
        [Tooltip("Düşünce gövdenin yükselmesi (devrilen harf altlığın kenarına yaslanır).")]
        [SerializeField] float downLift;
        [Tooltip("Havada süzülme genliği (uçan makineler; raid_tokens pieceState.machine.hover). Gövdeyi (torso) oynatır, taban yerinde kalır.")]
        [SerializeField] float hover;
        [Header("Makine (SonSalter_BaskinYenileme): yeni GLB'nin düğümleri")]
        [Tooltip("Tabansız gövde (govde). Boşsa body.")]
        [SerializeField] Transform torso;
        [Tooltip("Namlunun ucu (uc): atış, alev, üfleme ve zincir buradan çıkar.")]
        [SerializeField] Transform muzzle;
        [Tooltip("Oynayan parçalar: tepen namlu, kilitleyicinin çenesi, çapa robotunun çapası, bakım robotunun kolu.")]
        [SerializeField] Transform barrel, jaw, anchor, arm;
        [SerializeField] Transform[] rotors = new Transform[0];
        [SerializeField] Vector3 rotorAxis = Vector3.up;
        [Tooltip("raid_tokens pieceState.machine: süzülmenin hızı ve pervanenin dönüşü (radyan/sn).")]
        [SerializeField] float hoverSpeed = 2.6f, rotorSpeed = 34f;
        [Header("Revizyon 3: harf ve düşme ayrı menteşelerde")]
        [SerializeField] Transform letterPivot, fallPivot, aimingArm;
        [SerializeField] float turnSeconds = .2f;
        [SerializeField] bool preserveEmission;
        [Tooltip("Ek 5: halkanın, ön yüzün ve bandın durum rengi (oynadı, sırası geldi). Boşsa parça durum boyası almaz.")]
        [SerializeField] RaidPieceState state;
        [Tooltip("Kural etiketinin bağlandığı yükseklik (raid_tokens ruleObjects.labelTopU; tasarımın kartları). 0: tahtanın ortak yüksekliği.")]
        [SerializeField] float ruleLabelTop;
        [Tooltip("Döküm oluğunda inen gövde (kızgın bakım robotu): taban ve halka bunun dışında kalır. Boşsa parça inmez.")]
        [SerializeField] Transform sinking;
        [Tooltip("İnsan figürü (SonSalter_InsanFigurleri): duruşu tur ve düşme değişince bundan. Öteki parçalarda boş.")]
        [SerializeField] RaidFigure figure;
        [Tooltip("Köpeğin iki duruşu: oynayınca oturur. Öteki parçalarda boş.")]
        [SerializeField] RaidPoseSwap poseSwap;

        public int X, Y;
        public string Kind;
        /// <summary>Nesnenin kurulduğu görünüş (<see cref="RaidPieceLibrary.Object(string, RaidPieceLibrary.Look)"/>); değişince tahta parçayı yeniden kurar.</summary>
        [System.NonSerialized] public RaidPieceLibrary.Look Look;
        public Transform Body => body != null ? body : transform;
        public Transform Sinking => sinking;
        /// <summary>Makinenin tabansız gövdesi (süzülür, şişer, dağılır); öteki parçalarda <see cref="Body"/>.</summary>
        public Transform Torso => torso != null ? torso : Body;
        public Transform Muzzle => muzzle;
        public Transform Barrel => barrel;
        public Transform Jaw => jaw;
        public Transform Anchor => anchor;
        public Transform Arm => arm;
        public Transform FallBody => fallPivot != null ? fallPivot : Body;
        public RaidPieceState State => state;
        /// <summary>Kişinin figürü; harf taşında, makinede, nesnede null.</summary>
        public RaidFigure Figure => figure != null ? figure : null;
        public RaidPieceState.Turn MachineTurn => turn;
        public float RuleLabelTop => ruleLabelTop;
        public Quaternion DownRotation => (fallPivot != null ? fallRotation : bodyRotation) * Quaternion.Euler(downEuler);

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock mpb;
        Color[][] baseColors;
        Color[][] baseEmission;
        Material[][] baseMaterials;
        RaidPieceState.Style stateStyle;
        RaidPieceState.Turn turn;
        float flashUntil, flashLength = 1;
        Color flashColor;
        bool spent, down;
        /// <summary>Yerde yatan (düşmüş) duruş.</summary>
        public bool Down => down;
        /// <summary>Bu turda oynamış ekip parçası.</summary>
        public bool Spent => spent;
        Vector3 bodyRest;
        Quaternion bodyRotation;
        Vector3 bodyScale, torsoRest, torsoScale;
        float phase = float.NaN, lights = 1, ringBoost;
        Quaternion poseFrom, poseTo;
        float poseStarted;
        bool flipping;
        Quaternion letterRotation, fallRotation;
        Transform flipBody;

        void Awake() => Init();

        /// <summary>Boya ve poz başlangıçları. Oyunda Awake kurar; düzenleme kipinde (EditMode testleri tahtayı Awake'siz kurar) ilk
        /// poz ya da boya değişikliğinde kurulur. İkinci çağrı bir şey yapmaz.</summary>
        void Init()
        {
            if (mpb != null) return;
            mpb = new MaterialPropertyBlock();
            baseColors = new Color[tinted.Length][];
            baseEmission = new Color[tinted.Length][];
            baseMaterials = new Material[tinted.Length][];
            for (int i = 0; i < tinted.Length; i++)
            {
                if (tinted[i] == null || tinted[i].sharedMaterial == null) continue;
                var materials = baseMaterials[i] = tinted[i].sharedMaterials;
                baseColors[i] = new Color[materials.Length];
                baseEmission[i] = new Color[materials.Length];
                for (int j = 0; j < materials.Length; j++)
                {
                    baseColors[i][j] = materials[j] != null && materials[j].HasProperty(BaseColor) ? materials[j].GetColor(BaseColor) : Color.white;
                    baseEmission[i][j] = materials[j] != null && materials[j].HasProperty(EmissionColor) ? materials[j].GetColor(EmissionColor) : Color.black;
                }
            }
            bodyRest = Body.localPosition;
            bodyRotation = Body.localRotation;
            bodyScale = Body.localScale;
            if (letterPivot != null) letterRotation = letterPivot.localRotation;
            if (fallPivot != null) fallRotation = fallPivot.localRotation;
            torsoRest = Torso.localPosition;
            torsoScale = Torso.localScale;
        }

        /// <summary>Renderer'ların malzemeleri değişti (figür giydi): asıl renkler yeniden okunur, bloklar yeniden yazılır.</summary>
        public void Rebind() { mpb = null; Init(); Apply(); }

        public void SetHp(int value, int max)
        {
            if (hp != null) hp.text = Corrigible.Core.Loc.F("{0}/{1}", Mathf.Max(0, value), max);
        }

        public void SetBadges(string orderText, string flagText, Color flagColor)
        {
            if (order != null) { order.gameObject.SetActive(orderText != null); if (orderText != null) order.text = orderText; }
            if (flag != null) { flag.gameObject.SetActive(flagText != null); if (flagText != null) { flag.text = flagText; flag.color = flagColor; } }
        }

        /// <summary>Gövdenin geçici ölçeği (havanın çömelmesi, patlayan robotun şişmesi); <c>Vector3.one</c> geri koyar.</summary>
        public void Squash(Vector3 scale) { Init(); Torso.localScale = Vector3.Scale(torsoScale, scale); }

        /// <summary>Işıyan alt ağların çarpanı (EMP: titrer, söner); 1 olağan hâli.</summary>
        public void SetLights(float power)
        {
            if (Mathf.Approximately(lights, power)) return;
            Init(); lights = power; Apply();
        }

        /// <summary>Taban halkasının ek parlaklığı (patlayan robotun uyarı vuruşu); 0 olağan hâli.</summary>
        public void SetRingBoost(float boost)
        {
            if (Mathf.Approximately(ringBoost, boost)) return;
            Init(); ringBoost = boost; PaintState();
        }

        /// <summary>Gövdeyi tabanın içine indirir (raid_tokens ruleObjects.troughSinkU); tahta parçayı kurarken bir kez çağırır.</summary>
        public void Sink(float depth) { if (sinking != null) sinking.localPosition += Vector3.down * depth; }

        public void SetSelected(bool on) { if (selectRing != null && selectRing.activeSelf != on) selectRing.SetActive(on); }

        static readonly List<MeshFilter> modelFilters = new List<MeshFilter>();
        static readonly Dictionary<Mesh, (Vector3[] points, int[] corners)> modelMeshes = new Dictionary<Mesh, (Vector3[], int[])>();

        /// <summary>
        /// Işının parçanın görünen modeline (etkin ve açık ağlar; yazılar sayılmaz) en yakın çarptığı uzaklık, <paramref name="within"/>'den
        /// önceyse. Tahtanın fare seçimi önde duran birimin kutusu arkasında görünen birimi örtmesin diye kullanır (22 Aralık 2026,
        /// <c>RaidBoard3D.SeenUnit</c>). Ağlar her çağrıda toplanır: taşınan yük gibi sonradan bağlanan parçalar da sayılır. Okunamayan ağ sayılmaz.
        /// </summary>
        public bool RaycastModel(Ray ray, float within, out float distance)
        {
            distance = within;
            bool hit = false;
            GetComponentsInChildren(false, modelFilters);
            foreach (var f in modelFilters)
            {
                if (!f.TryGetComponent<MeshRenderer>(out var r) || !r.enabled || f.TryGetComponent<TMP_Text>(out _) || f.TryGetComponent<TMP_SubMesh>(out _)) continue;
                var mesh = f.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                if (!r.bounds.IntersectRay(ray, out float near) || near >= distance) continue;
                if (!modelMeshes.TryGetValue(mesh, out var data)) modelMeshes[mesh] = data = (mesh.vertices, mesh.triangles);
                // Yerel uzayda aranır: doğrusal dönüşüm ışının parametresini korur, ışının yönü birim olduğundan t dünya uzaklığıdır
                var toLocal = f.transform.worldToLocalMatrix;
                Vector3 o = toLocal.MultiplyPoint3x4(ray.origin), d = toLocal.MultiplyVector(ray.direction);
                var points = data.points; var corners = data.corners;
                for (int k = 0; k + 2 < corners.Length; k += 3)
                    if (Triangle(o, d, points[corners[k]], points[corners[k + 1]], points[corners[k + 2]], out float t) && t < distance) { distance = t; hit = true; }
            }
            return hit;
        }

        /// <summary>Möller–Trumbore, iki yüzlü: ışın (o, d) üçgene t &gt; 0'da çarpar mı.</summary>
        static bool Triangle(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0;
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (det == 0) return false;
            float inv = 1f / det;
            var s = o - a;
            float u = Vector3.Dot(s, p) * inv;
            if (u < 0 || u > 1) return false;
            var q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(d, q) * inv;
            if (v < 0 || u + v > 1) return false;
            t = Vector3.Dot(e2, q) * inv;
            return t > 0;
        }

        /// <summary>Kaynak kolunun modeldeki −Z burnunu hedefe yöneltir; yalnız görünümü değiştirir.</summary>
        public bool AimAt(Vector3 target)
        {
            if (aimingArm == null) return false;
            var direction = target - aimingArm.position; direction.y=0;
            if (direction.sqrMagnitude > .0001f)
                aimingArm.rotation = Quaternion.LookRotation(-direction,Vector3.up);
            return true;
        }

        public void SetSpent(bool on)
        {
            if (spent == on) return;
            Init();
            spent = on; ApplyPose(standee && !down && Application.isPlaying); Apply();
        }

        /// <summary>Durum renkleri (<see cref="RaidPieceLibrary.pieceState"/>); tahta parçayı kurarken verir.</summary>
        public void SetStateStyle(RaidPieceState.Style style) { Init(); stateStyle = style; PaintState(); }

        /// <summary>Makinenin makine evresindeki hâli: taban halkasının ışıması (Ek5-V16). Ekip parçasında görünüşü değiştirmez.</summary>
        public void SetMachineTurn(RaidPieceState.Turn value)
        {
            if (turn == value) return;
            Init();
            turn = value; PaintState();
        }

        public void SetDown(bool on) { if (down == on) return; Init(); down = on; ApplyPose(); Apply(); }

        /// <summary>Kişi YZ'nin tarafında (<see cref="RaidPieceState.Turned"/>): ceket ve taban makine renklerini alır.</summary>
        public void SetTurned(bool on)
        {
            if (state == null || state.Turned == on) return;
            Init();
            state.Turned = on; PaintState();
        }

        /// <summary>Telsiz istasyonunun yanan lambaları (<see cref="RaidPieceState.LitLamps"/>; <see cref="RaidStationLook"/> yazar). Durumu
        /// olmayan parçada bir şey yapmaz.</summary>
        public void SetLamps(int litMask)
        {
            if (state == null || state.LitLamps == litMask) return;
            Init();
            state.LitLamps = litMask; PaintState();
        }

        /// <summary>Kâğıt etiketler tahtanın havuzunda çizilir; eski prefab yazıları üst üste gelmesin.</summary>
        public void SetWorldLabelsVisible(bool on)
        {
            if (hp != null) hp.gameObject.SetActive(on);
            if (order != null) order.gameObject.SetActive(on);
            if (flag != null) flag.gameObject.SetActive(on);
        }

        public float VisualHeight
        {
            get
            {
                float top = 0.4f;
                foreach (var r in Body.GetComponentsInChildren<Renderer>())
                    if (r.GetComponent<TMP_SubMesh>() == null && r.GetComponent<TMP_Text>() == null) top = Mathf.Max(top, r.bounds.max.y - transform.position.y);
                return Mathf.Clamp(top, 0.25f, 1.6f);
            }
        }

        void ApplyPose(bool animate = false)
        {
            knockUntil = 0;
            Body.localScale = bodyScale;
            Body.localPosition = bodyRest + (down ? Vector3.up * downLift : Vector3.zero);
            if (spentMark != null) spentMark.SetActive(spent && !down);
            flipBody = letterPivot != null ? letterPivot : Body;
            if (fallPivot != null) fallPivot.localRotation = down ? DownRotation : fallRotation;
            var rest = letterPivot != null ? letterRotation : bodyRotation;
            var rotation = fallPivot == null && down ? DownRotation : rest * (standee && spent && !down ? Quaternion.Euler(0, 180, 0) : Quaternion.identity);
            flipping = animate;
            if (animate) { poseFrom = flipBody.localRotation; poseTo = rotation; poseStarted = Time.time; }
            else flipBody.localRotation = rotation;
            if (stateLabel != null)
            {
                stateLabel.gameObject.SetActive(down || spent);
                stateLabel.text = down ? Corrigible.Core.Loc.T("DÜŞTÜ") : Corrigible.Core.Loc.T("TUR BİTTİ");
            }
            if (figure != null) figure.SetTurn(spent, down);
            if (poseSwap != null) poseSwap.SetTurn(spent && !down);
        }

        public void Flash(Color color, float seconds = 0.35f)
        {
            flashColor = color; flashLength = seconds; flashUntil = Time.time + seconds;
        }

        float knockUntil, knockLength, knockTilt;
        Vector3 knockOffset, knockAxis;

        /// <summary>
        /// Darbe yiyen gövde <paramref name="direction"/> (dünya, yatay) yönünde sarsılır, eğilir ve yerine döner; kökü yerinde kalır, itme ve
        /// kayma aynı anda oynayabilir. Kökün kendisi canlandırılan parçada ve yatan gövdede yok.
        /// </summary>
        public void Knock(Vector3 direction, float distance, float tilt, float seconds)
        {
            if (body == null || down || seconds <= 0) return;
            Init();
            var parent = Body.parent != null ? Body.parent : transform;
            knockOffset = parent.InverseTransformVector(direction * distance);
            knockAxis = parent.InverseTransformDirection(Vector3.Cross(Vector3.up, direction));
            knockTilt = tilt; knockLength = seconds; knockUntil = Time.time + seconds;
        }

        /// <summary>Sarsılan gövdenin bu anki hâli (test).</summary>
        public bool Knocked => knockUntil > 0;

        void UpdateKnock()
        {
            float t = 1 - Mathf.Clamp01((knockUntil - Time.time) / knockLength);
            // Hızlı savrulma, sönen geri dönüş
            float k = Mathf.Sin(Mathf.Sqrt(t) * Mathf.PI) * (1 - t * 0.35f);
            var rest = hover > 0 && torso == null ? Body.localPosition : bodyRest;
            bool over = t >= 1;
            Body.localPosition = over ? rest : rest + knockOffset * k;
            if (Body != flipBody || !flipping) Body.localRotation = over ? RestRotation : Quaternion.AngleAxis(knockTilt * k, knockAxis) * RestRotation;
            if (over) knockUntil = 0;
        }

        /// <summary>Ayakta duran gövdenin dönüşü (harfi ayrı menteşede olmayan piyon tur sonunda arkasını döner).</summary>
        Quaternion RestRotation => letterPivot == null && standee && spent ? bodyRotation * Quaternion.Euler(0, 180, 0) : bodyRotation;

        void Update()
        {
            if (flipping)
            {
                float t = Mathf.Clamp01((Time.time - poseStarted) / Mathf.Max(.01f,turnSeconds));
                flipBody.localRotation = Quaternion.Slerp(poseFrom, poseTo, t * t * (3 - 2 * t));
                if (t >= 1) flipping = false;
            }
            if (hover > 0 && !down)
            {
                // Evre ilk karedeki sütundan: makine yürürken süzülüşü sıçramaz
                if (float.IsNaN(phase)) phase = X;
                Torso.localPosition = torsoRest + Vector3.up * (Mathf.Sin(Time.time * hoverSpeed + phase) * hover);
            }
            if (!down)
                for (int i = 0; i < rotors.Length; i++)
                    if (rotors[i] != null) rotors[i].Rotate(rotorAxis, (i == 1 || i == 2 ? -rotorSpeed : rotorSpeed) * Mathf.Rad2Deg * Time.deltaTime, Space.Self);
            if (knockUntil > 0) UpdateKnock();
            if (flashUntil > 0) { Apply(); if (Time.time > flashUntil) flashUntil = 0; }
        }

        void Apply()
        {
            float f = FlashAmount;
            for (int i = 0; i < tinted.Length; i++)
            {
                if (tinted[i] == null || baseColors[i] == null) continue;
                // Çok malzemeli parçalarda (dolabın üç yüzü) her malzemenin boyası ayrı kalır.
                for (int j = 0; j < baseColors[i].Length; j++) Paint(i, j, f);
            }
        }

        /// <summary>Yalnız durum alt ağlarını (halka, ön yüz, bant) yazar; parçanın öteki renderer'ları bloksuz kalır.</summary>
        void PaintState()
        {
            if (state == null) return;
            float f = FlashAmount;
            for (int i = 0; i < tinted.Length; i++)
            {
                if (tinted[i] == null || baseColors[i] == null) continue;
                for (int j = 0; j < baseColors[i].Length; j++) if (state.Owns(tinted[i], j)) Paint(i, j, f);
            }
        }

        float FlashAmount => flashUntil > 0 ? Mathf.Clamp01((flashUntil - Time.time) / flashLength) : 0;

        void Paint(int i, int j, float flash)
        {
            bool played = spent && !down;
            tinted[i].GetPropertyBlock(mpb, j);
            var rest = played ? Color.Lerp(baseColors[i][j], spentTint, spentBlend) : baseColors[i][j];
            // Işıma doğrusal yazılır (SetVector): malzemenin [HDR] ışıması gölgelendiriciye dönüştürülmeden gider, SetColor ise bloktaki
            // rengi bir kez daha doğrusala çevirirdi (halka 1,4 → 2,1 olur, yeşili ve mavisi kaybolurdu)
            var emission = preserveEmission ? (Vector4)baseEmission[i][j] : new Vector4(0, 0, 0, 1);
            // Düşen figürün ceketi ve halkası da söner (harf taşında yatan harf kendi renginde kalırdı)
            if (state != null) state.Paint(stateStyle, tinted[i], j, baseMaterials[i][j], turn, figure != null ? spent || down : played, ref rest, ref emission, mpb);
            mpb.SetColor(BaseColor, Color.Lerp(rest, flashColor, flash * 0.65f));
            if (ringBoost > 0 && state != null && state.Ring.Is(tinted[i], j)) emission *= 1 + ringBoost;
            mpb.SetVector(EmissionColor, emission * lights);
            tinted[i].SetPropertyBlock(mpb, j);
        }
    }
}
