using System.Collections.Generic;
using Corrigible.Core;
using UnityEngine;

namespace Corrigible.Game.Raid
{
    /// <summary>
    /// Zemin halesi (SonSalter_BaskinYenileme §1): ekipte yeşil, makinede kırmızı, sırası gelende güçlü; kopya dolabında ve telsiz
    /// istasyonunda kendi renginde. Kendi havuzu <c>marksRoot</c> altındadır, parçanın çocuğu değildir: tıklamaya, hayalete ve kontura
    /// karışmaz. Her karede parçayı izler (yürüyen, itilen).
    /// </summary>
    public sealed partial class RaidBoard3D
    {
        readonly List<MeshRenderer> haloQuads = new List<MeshRenderer>();
        MaterialPropertyBlock haloBlock;
        int haloUsed;

        /// <summary>Görünen haleler (testler okur).</summary>
        public int HaloCount => haloUsed;

        void SyncHalos()
        {
            haloUsed = 0;
            var style = lib != null ? lib.halo : null;
            if (style != null && style.material != null && marksRoot != null && lastState != null)
            {
                foreach (var u in lastState.Units)
                    if (units.TryGetValue(u.Id, out var p) && p != null && p.gameObject.activeSelf && HaloOf(u, p, style) is RaidHaloStyle.Entry e) Halo(p.transform, e, style);
                foreach (var p in objects.Values)
                {
                    if (p == null || !p.gameObject.activeSelf) continue;
                    if (p.Kind == "spawner") Halo(p.transform, style.spawner, style);
                    else if (p.Kind == Baskin.StationKind) Halo(p.transform, style.station, style);
                }
            }
            for (int i = haloUsed; i < haloQuads.Count; i++) if (haloQuads[i] != null && haloQuads[i].gameObject.activeSelf) haloQuads[i].gameObject.SetActive(false);
        }

        /// <summary>Birimin halesi: makine (ve taraf değiştiren) hep, ekip yalnız ayakta ve oynamamışken.</summary>
        static RaidHaloStyle.Entry? HaloOf(Baskin.Unit u, RaidPiece p, RaidHaloStyle style)
        {
            if (p.Down) return null;
            if (u.Side == 'e' || Baskin.IsTurncoat(u)) return p.MachineTurn == RaidPieceState.Turn.Active ? style.machineActive : style.machine;
            return p.Spent ? null : style.team;
        }

        void Halo(Transform piece, in RaidHaloStyle.Entry e, RaidHaloStyle style)
        {
            if (haloUsed == haloQuads.Count) haloQuads.Add(null);
            var r = haloQuads[haloUsed] != null ? haloQuads[haloUsed] : haloQuads[haloUsed] = NewCueQuad();
            haloUsed++;
            if (r.sharedMaterial != style.material) { r.sharedMaterial = style.material; r.name = "Ground halo"; }
            var at = piece.localPosition;
            r.transform.localPosition = new Vector3(at.x, style.y, at.z);
            r.transform.localScale = new Vector3(e.size, 1, e.size);
            haloBlock ??= new MaterialPropertyBlock();
            haloBlock.SetColor(CueBase, new Color(e.color.r, e.color.g, e.color.b, e.power));
            r.SetPropertyBlock(haloBlock);
            if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
        }
    }
}
