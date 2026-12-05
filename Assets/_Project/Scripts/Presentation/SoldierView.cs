using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Visuals for one person: body, weapon, muzzle flash, ring (blue = police, red = suspect,
    /// yellow = civilian), status badge (hands up / cuffed / stunned), HP bar for squadmates, corpse.
    /// </summary>
    public sealed class SoldierView : MonoBehaviour
    {
        const float CorpseDuration = 9999f; // bodies stay: the scene tells the story

        public bool IsVisible { get; private set; } = true;

        Soldier soldier;
        Transform rig;
        SpriteRenderer body, weapon, flash, ring, badge, hpBack, hpFill;
        Transform hpFillT;
        WeaponStats shownWeapon;
        float hitFlash;
        bool showBars;
        Color ringColor;

        public static SoldierView Create(Soldier s, Team localTeam)
        {
            var v = s.gameObject.AddComponent<SoldierView>();
            v.Build(s, localTeam);
            s.View = v;
            return v;
        }

        static SpriteRenderer MakeRenderer(string name, Transform parent, Sprite sprite, int order, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = ProceduralArt.SpriteMaterial;
            sr.sortingOrder = order;
            return sr;
        }

        void Build(Soldier s, Team localTeam)
        {
            soldier = s;
            Color tc = ProceduralArt.TeamColor(s.Team);
            ringColor = s.IsLocalPlayer ? new Color(0.95f, 0.93f, 0.8f, 0.55f) : new Color(tc.r, tc.g, tc.b, 0.6f);

            ring = MakeRenderer("Ring", transform, ProceduralArt.Ring, SortOrder.Actors - 1, Vector3.zero);
            ring.color = ringColor;
            ring.transform.localScale = Vector3.one * 0.95f;

            rig = new GameObject("Rig").transform;
            rig.SetParent(transform, false);
            body = MakeRenderer("Body", rig, ProceduralArt.SoldierBody(s.Look), SortOrder.Actors, Vector3.zero);
            weapon = MakeRenderer("Weapon", rig, null, SortOrder.Actors + 1, new Vector3(0.14f, -0.03f, 0f));
            flash = MakeRenderer("MuzzleFlash", rig, ProceduralArt.MuzzleFlash, SortOrder.ActorEffects, Vector3.zero);
            flash.enabled = false;

            badge = MakeRenderer("Badge", transform, ProceduralArt.Ring, SortOrder.Indicators, Vector3.zero);
            badge.enabled = false;

            showBars = s.Team == localTeam && !s.IsLocalPlayer;
            hpBack = MakeRenderer("HpBack", transform, ProceduralArt.Square, SortOrder.Indicators, new Vector3(0f, 0.6f, 0f));
            hpBack.color = new Color(0f, 0f, 0f, 0.6f);
            hpBack.transform.localScale = new Vector3(0.8f, 0.1f, 1f);
            hpFill = MakeRenderer("HpFill", transform, ProceduralArt.Square, SortOrder.Indicators + 1, new Vector3(0f, 0.6f, 0f));
            hpFill.color = new Color(0.45f, 0.85f, 0.5f);
            hpFillT = hpFill.transform;

            s.Damaged += _ => hitFlash = 1f;
        }

        public void SetVisible(bool visible) => IsVisible = visible;

        void LateUpdate()
        {
            if (soldier == null || soldier.Weapon == null) return;

            WeaponStats ws = soldier.Weapon.Stats;
            if (ws != shownWeapon)
            {
                shownWeapon = ws;
                weapon.sprite = ProceduralArt.Weapon(ws.weaponClass);
                flash.transform.localPosition = new Vector3(0.14f + ProceduralArt.WeaponLength(ws.weaponClass), -0.03f, 0f);
            }

            bool alive = soldier.IsAlive;
            float sinceDeath = Time.time - soldier.DeathTime;
            bool show = IsVisible && (alive || sinceDeath < CorpseDuration);
            SoldierStatus status = soldier.Status;

            body.enabled = show;
            weapon.enabled = show && alive && soldier.Armed;
            ring.enabled = show && alive;
            bool bars = show && alive && showBars;
            hpBack.enabled = hpFill.enabled = bars;

            rig.rotation = Quaternion.Euler(0f, 0f, MathUtil.Angle(soldier.Facing));

            if (!alive)
            {
                flash.enabled = false;
                badge.enabled = false;
                rig.localScale = Vector3.one * 1.05f;
                body.sortingOrder = SortOrder.Corpses;
                body.color = new Color(0.42f, 0.4f, 0.38f, 1f);
                return;
            }

            // Kneeling (surrendered / restrained) people look smaller.
            float scale = status == SoldierStatus.Active ? (soldier.IsMoving ? 1f + Mathf.Sin(Time.time * 15f) * 0.025f : 1f) : 0.86f;
            rig.localScale = new Vector3(scale, scale, 1f);
            body.sortingOrder = SortOrder.Actors;
            hitFlash = Mathf.MoveTowards(hitFlash, 0f, Time.deltaTime * 6f);
            body.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.4f), hitFlash);

            bool flashing = soldier.Armed && Time.time - soldier.Weapon.LastShotTime < 0.05f && !ws.IsNonLethal;
            flash.enabled = show && flashing;
            if (flashing) flash.transform.localScale = new Vector3(Random.Range(0.8f, 1.2f), Random.Range(0.7f, 1.3f), 1f);

            // Status badge: yellow pulse = hands up, green = cuffed, white flicker = stunned.
            badge.enabled = show && (status != SoldierStatus.Active || soldier.IsStunned);
            if (badge.enabled)
            {
                Color c;
                float size;
                if (status == SoldierStatus.Restrained) { c = new Color(0.4f, 0.9f, 0.5f, 0.8f); size = 0.7f; }
                else if (status == SoldierStatus.Surrendered) { c = new Color(1f, 0.85f, 0.2f, 0.6f + 0.3f * Mathf.Sin(Time.time * 8f)); size = 1.2f; }
                else { c = new Color(1f, 1f, 1f, 0.4f + 0.4f * Mathf.Sin(Time.time * 20f)); size = 1.05f; }
                badge.color = c;
                badge.transform.localScale = Vector3.one * size;
            }
            ring.color = status == SoldierStatus.Restrained ? new Color(0.4f, 0.9f, 0.5f, 0.5f) : ringColor;

            if (bars)
            {
                float hp = soldier.Health / Soldier.MaxHealth;
                hpFillT.localScale = new Vector3(0.76f * hp, 0.06f, 1f);
                hpFillT.localPosition = new Vector3(-0.38f * (1f - hp), 0.6f, 0f);
            }
        }
    }
}
