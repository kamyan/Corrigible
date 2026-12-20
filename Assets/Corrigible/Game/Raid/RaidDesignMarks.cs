using System;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Ek 4 · E5 B3b: tasarımın yer işaretleri ve yürüyüş yolu (Ek5-B5: PROMPT_rev6_ek5 §3.5; board7.js:107–129). Her işaret kareye oturan
    /// dokulu düzlem: URP Unlit Transparent, ZWrite kapalı, gölgesiz; ton eşlemeli dünyada (Ek4-V164; malzeme rengi tasarımın ham değeri).
    /// Çizim sırası malzemenin kuyruğunda (3000 + raid_tokens <c>marks.rev6.renderOrder</c>; yol 3000 + <c>marks.path.renderOrder</c>;
    /// menfez 3000 + <c>marks.rev6.vent.renderOrder</c>, ötekilerin altında).
    /// Boyut ve yükseklikler <c>marks.rev6.sizes</c> / <c>marks.rev6.y</c>, menfez <c>marks.rev6.vent</c>, yol <c>marks.path.*</c> (birim). Değerleri ve malzemeleri tek
    /// seferlik sahne betiği yazar; testi tokenla karşılaştırır. Malzemeler boşsa (<see cref="Ready"/> false) tahta bugünkü (px'li)
    /// işaretleri çizer. Ek5-H2: kopya niyetinin hedefinde tasarımın hayaleti (<see cref="ghost"/> kesik halka + <see cref="ghostModel"/> ile
    /// kopyalanacak makinenin saydam modeli; <c>marks.rev6.ghost</c>).
    /// </summary>
    [Serializable]
    public sealed class RaidDesignMarks
    {
        [Tooltip("isaret_walk: yürüyüş alanı (Marks.Moves).")] public Material walk;
        [Tooltip("isaret_hover: üzerine gelinen yürüyüş karesi (Marks.Hover; yürüyüş işaretinin yerine).")] public Material hover;
        [Tooltip("isaret_hoverObj: üzerine gelinen bina ya da nesne (Marks.Hover).")] public Material hoverObj;
        [Tooltip("isaret_exit: ÇIKIŞ kareleri (Marks.Exits, kaçışta).")] public Material exit;
        [Tooltip("isaret_target: niyetin ya da önizlemenin vuracağı kare (Marks.Danger).")] public Material target;
        [Tooltip("isaret_targetX: iptal edilen niyetin hedefi (SetIntentPresentation \"cancel\", düşen makine).")] public Material targetX;
        [Tooltip("isaret_incoming: savunmada gelecek turun makine kareleri (Marks.Spawns, kare boş).")] public Material incoming;
        [Tooltip("isaret_brackets: yetenek hedefi (Marks.Targets).")] public Material brackets;
        [Tooltip("isaret_bracketHot: üzerine gelinen yetenek hedefi.")] public Material bracketHot;
        [Tooltip("isaret_guide: rehberin gösterdiği kare (SetGuideTile).")] public Material guide;
        [Tooltip("isaret_rings: savunmada GELDİ makinesinin karesi (Marks.Spawns, karede makine).")] public Material rings;
        [Tooltip("isaret_sel: seçili birim (Marks.Selected).")] public Material sel;
        [Tooltip("isaret_vent: menfez çiftinin iki ucu (durağan; öteki işaretlerin altında). Ek5-S72, Ek5-V91.")] public Material vent;
        [Tooltip("isaret_ghost: kopya niyetinin hedefi (Marks.Clones): tasarımın hayaletinin kesik kahverengi halkası (aboard8.js :150; Ek5-S163 a).")]
        public Material ghost;
        [Tooltip("Hayaletin modeli: kopyalanacak makinenin parçasının bütün ağları bu malzemeyle (URP Unlit Transparent düz renk, ZWrite kapalı, " +
                 "gölgesiz; marks.rev6.ghost.model). Ek5-S163 a.")]
        public Material ghostModel;
        [Tooltip("Yol: düz renk (#1D4F9E) Unlit Transparent.")] public Material path;
        [Tooltip("Yolun bantta okun yönündeki bedava parçası (marks.pathFree, Ek5-S156 a): düz renk (#9CC2FF) Unlit Transparent. Boşsa bedava adımlar sayılan adım gibi çizilir.")]
        public Material pathFree;

        [Header("Boyut (birim; marks.rev6.sizes)")]
        [Min(0.1f)] public float size = 0.96f;
        [Min(0.1f)] public float hoverObjSize = 1f, guideSize = 1.02f, ringsSize = 1.04f, selSize = 0.96f, ventSize = 0.96f;
        [Tooltip("Hayaletin halkası (marks.rev6.ghost.size).")] [Min(0.1f)] public float ghostSize = 1f;

        [Header("Yükseklik (birim, pafta üstünden; marks.rev6.y)")]
        public float yWalk = 0.006f;
        public float yExit = 0.006f, yHover = 0.007f, yHoverObj = 0.007f, yTarget = 0.0065f, yTargetX = 0.0065f, yIncoming = 0.0065f,
            yRings = 0.007f, yBrackets = 0.0075f, ySel = 0.0085f, yGuide = 0.008f, yVent = 0.005f;
        [Tooltip("Hayaletin halkası (marks.rev6.ghost.y).")] public float yGhost = 0.0068f;
        [Tooltip("Hayaletin modelinin yönü: tasarımın rotation.y'si, radyan (marks.rev6.ghost.model.yawRad; Unity Y = −değer × 180/π).")]
        public float ghostYawRad = -0.6f;

        [Header("Yol (birim; marks.path)")]
        [Tooltip("Kesik parçanın boyu ve eni (segUnits).")] public Vector2 pathSegment = new Vector2(0.16f, 0.08f);
        [Min(0.01f)] public float pathStep = 0.26f;
        public float pathY = 0.013f;
        [Min(0)] public float pathTrimStart = 0.42f, pathTrimEnd = 0.38f, pathCornerGap = 0.1f, pathJointRadius = 0.075f;
        public float pathJointY = 0.014f;
        [Min(3)] public int pathJointSegments = 24;
        [Tooltip("Uç üçgeni (yolun yönünde +x; arrow).")] public Vector2[] pathArrow = { new Vector2(0.21f, 0), new Vector2(-0.1f, 0.16f), new Vector2(-0.1f, -0.16f) };
        [Min(0)] public float pathArrowBack = 0.3f;
        public float pathArrowY = 0.014f;

        [Header("Yolun bedava parçası (birim; marks.pathFree, Ek5-H1b)")]
        [Tooltip("İnce kesiğin boyu ve eni (aboard8.js:156: 0,07 × 0,034).")] public Vector2 pathFreeSegment = new Vector2(0.07f, 0.034f);
        [Min(0.01f)] public float pathFreeStep = 0.15f;

        /// <summary>Tahtanın kullandığı işaretlerin malzemeleri tam mı (rehber isteğe bağlı).</summary>
        public bool Ready => walk != null && hover != null && hoverObj != null && exit != null && target != null && targetX != null && incoming != null
                             && brackets != null && bracketHot != null && rings != null && sel != null && vent != null && path != null
                             && ghost != null && ghostModel != null;
    }
}
