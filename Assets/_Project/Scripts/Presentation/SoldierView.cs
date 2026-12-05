using UnityEngine;

namespace BlackZone
{
    /// <summary>Visuals for one soldier: body, weapon, muzzle flash, team ring, HP bar, corpse.</summary>
    public sealed class SoldierView : MonoBehaviour
    {
        const float CorpseDuration = 6f;

        public bool IsVisible { get; private set; } = true;

        Soldier soldier;
        Transform rig;
        SpriteRenderer body, weapon, flash, ring, hpBack, hpFill, armorFill;
        Transform hpFillT, armorFillT;
        WeaponClass shownWeapon = (WeaponClass)(-1);
        float hitFlash;
        bool showBars;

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
            Color ringColor = s.IsLocalPlayer ? new Color(0.95f, 0.93f, 0.8f, 0.55f)
                : s.Team == localTeam ? new Color(0.35f, 0.8f, 1f, 0.55f)
                : new Color(1f, 0.3f, 0.22f, 0.65f);

            ring = MakeRenderer("TeamRing", transform, ProceduralArt.Ring, SortOrder.Actors - 1, Vector3.zero);
            ring.color = ringColor;
            ring.transform.localScale = Vector3.one * 0.95f;

            rig = new GameObject("Rig").transform;
            rig.SetParent(transform, false);
            body = MakeRenderer("Body", rig, ProceduralArt.SoldierBody(s.Team), SortOrder.Actors, Vector3.zero);
            weapon = MakeRenderer("Weapon", rig, null, SortOrder.Actors + 1, new Vector3(0.14f, -0.03f, 0f));
            flash = MakeRenderer("MuzzleFlash", rig, ProceduralArt.MuzzleFlash, SortOrder.ActorEffects, Vector3.zero);
            flash.enabled = false;

            showBars = !s.IsLocalPlayer;
            hpBack = MakeRenderer("HpBack", transform, ProceduralArt.Square, SortOrder.Indicators, new Vector3(0f, 0.62f, 0f));
            hpBack.color = new Color(0f, 0f, 0f, 0.6f);
            hpBack.transform.localScale = new Vector3(0.8f, 0.16f, 1f);
            hpFill = MakeRenderer("HpFill", transform, ProceduralArt.Square, SortOrder.Indicators + 1, new Vector3(0f, 0.645f, 0f));
            hpFill.color = s.Team == localTeam ? new Color(0.45f, 0.85f, 0.5f) : new Color(0.95f, 0.3f, 0.25f);
            hpFillT = hpFill.transform;
            armorFill = MakeRenderer("ArmorFill", transform, ProceduralArt.Square, SortOrder.Indicators + 1, new Vector3(0f, 0.585f, 0f));
            armorFill.color = new Color(0.55f, 0.75f, 0.95f);
            armorFillT = armorFill.transform;

            s.Damaged += _ => hitFlash = 1f;
        }

        public void SetVisible(bool visible) => IsVisible = visible;

        void LateUpdate()
        {
            if (soldier == null || soldier.Weapon == null) return;

            WeaponClass wc = soldier.Weapon.Stats.weaponClass;
            if (wc != shownWeapon)
            {
                shownWeapon = wc;
                weapon.sprite = ProceduralArt.Weapon(wc);
                flash.transform.localPosition = new Vector3(0.14f + ProceduralArt.WeaponLength(wc), -0.03f, 0f);
            }

            bool alive = soldier.IsAlive;
            float sinceDeath = Time.time - soldier.DeathTime;
            bool show = IsVisible && (alive || sinceDeath < CorpseDuration);

            body.enabled = show;
            weapon.enabled = show && alive;
            ring.enabled = show && alive;
            bool bars = show && alive && showBars;
            hpBack.enabled = hpFill.enabled = armorFill.enabled = bars;

            rig.rotation = Quaternion.Euler(0f, 0f, MathUtil.Angle(soldier.Facing));

            if (alive)
            {
                float bob = soldier.IsMoving ? 1f + Mathf.Sin(Time.time * 15f) * 0.025f : 1f;
                rig.localScale = new Vector3(bob, bob, 1f);
                body.sortingOrder = SortOrder.Actors;
                hitFlash = Mathf.MoveTowards(hitFlash, 0f, Time.deltaTime * 6f);
                body.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.4f), hitFlash);

                bool flashing = Time.time - soldier.Weapon.LastShotTime < 0.05f;
                flash.enabled = show && flashing;
                if (flashing) flash.transform.localScale = new Vector3(Random.Range(0.8f, 1.2f), Random.Range(0.7f, 1.3f), 1f);

                if (bars)
                {
                    float hp = soldier.Health / Soldier.MaxHealth;
                    hpFillT.localScale = new Vector3(0.76f * hp, 0.06f, 1f);
                    hpFillT.localPosition = new Vector3(-0.38f * (1f - hp), 0.645f, 0f);
                    float ar = soldier.Armor / 100f;
                    armorFillT.localScale = new Vector3(0.76f * ar, 0.04f, 1f);
                    armorFillT.localPosition = new Vector3(-0.38f * (1f - ar), 0.585f, 0f);
                }
            }
            else
            {
                flash.enabled = false;
                rig.localScale = Vector3.one * 1.05f;
                body.sortingOrder = SortOrder.Corpses;
                float fade = Mathf.Clamp01((CorpseDuration - sinceDeath) / 1.5f);
                body.color = new Color(0.45f, 0.42f, 0.4f, fade);
            }
        }
    }
}
