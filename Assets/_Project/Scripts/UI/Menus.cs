using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BlackZone
{
    /// <summary>
    /// Pre- and post-mission screens: title → operator select → loadout → briefing, and the
    /// after-action report. Built in code in the same "command terminal" style as the HUD.
    /// </summary>
    public sealed class Menus : MonoBehaviour
    {
        /// <summary>player loadout, AI squad operators</summary>
        public event Action<Loadout, List<OperatorDefinition>> DeployRequested;
        public event Action RetryRequested;
        public event Action MenuRequested;

        RectTransform root;
        GameObject title, operators, loadout, briefing, report;
        OperatorDefinition selectedOp = OperatorCatalog.All[0];
        Loadout current;

        readonly List<KeyValuePair<Outline, OperatorDefinition>> opCards = new List<KeyValuePair<Outline, OperatorDefinition>>();
        readonly List<KeyValuePair<Outline, object>> kitButtons = new List<KeyValuePair<Outline, object>>();
        Text loadoutHeader, loadoutInfo, briefingTeam, reportTitle, reportBody, reportGrade;

        static readonly Vector2 C = new Vector2(0.5f, 0.5f);

        public static Menus Create()
        {
            Canvas canvas = UIFactory.CreateCanvas("Menus", 20);
            var m = canvas.gameObject.AddComponent<Menus>();
            m.root = (RectTransform)canvas.transform;
            m.Build();
            return m;
        }

        // ================================================================== screens

        GameObject Screen(string name)
        {
            var rt = UIFactory.Stretch(name, root);
            UIFactory.AddImage(rt, new Color(0.02f, 0.025f, 0.03f, 0.96f), null, true);
            var safe = UIFactory.Stretch("Safe", rt);
            safe.gameObject.AddComponent<SafeArea>();
            rt.gameObject.SetActive(false);
            return rt.gameObject;
        }

        Transform Body(GameObject screen) => screen.transform.Find("Safe");

        Text Label(Transform parent, string text, int size, Color color, Vector2 pos, Vector2 sizeDelta, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = UIFactory.Label("Text", parent, text, size, align, color, C, C, C, pos, sizeDelta);
            if (align != TextAnchor.MiddleCenter || sizeDelta.y > 60) t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        void Show(GameObject screen)
        {
            foreach (var s in new[] { title, operators, loadout, briefing, report }) s.SetActive(s == screen);
        }

        public void Hide() => Show(null);

        void Build()
        {
            BuildTitle();
            BuildOperators();
            BuildLoadout();
            BuildBriefing();
            BuildReport();
            Show(title);
        }

        void BuildTitle()
        {
            title = Screen("Title");
            Transform b = Body(title);
            Label(b, "OPERATION: BLACK ZONE", 76, UIFactory.Frame, new Vector2(0, 220), new Vector2(1600, 100));
            Label(b, "UNIDADE DE RESPOSTA TÁTICA", 28, UIFactory.TextDim, new Vector2(0, 150), new Vector2(1200, 40));
            Label(b, "Suspeitos armados tomaram o Edifício Kestrel e mantêm reféns.\nEntra, controla cada sala, prende quem se render e tira os civis em segurança.",
                  24, UIFactory.TextMain, new Vector2(0, 40), new Vector2(1300, 90));
            UIFactory.MakeButton("Start", b, "<b>NOVA OPERAÇÃO</b>", 36, C, new Vector2(0, -120), new Vector2(460, 100), () => Show(operators));
        }

        void BuildOperators()
        {
            operators = Screen("Operators");
            Transform b = Body(operators);
            Label(b, "ESCOLHE O TEU OPERADOR", 44, UIFactory.Frame, new Vector2(0, 440), new Vector2(1200, 60));
            Label(b, "Os outros quatro formam a tua equipa (controlada pela IA).", 20, UIFactory.TextDim, new Vector2(0, 395), new Vector2(1200, 30));

            for (int i = 0; i < OperatorCatalog.All.Length; i++)
            {
                OperatorDefinition op = OperatorCatalog.All[i];
                int col = i % 3, row = i / 3;
                Vector2 pos = new Vector2(-560 + col * 560, 200 - row * 300);
                var card = UIFactory.MakeButton("Op" + i, b, "", 20, C, pos, new Vector2(530, 280), () => SelectOperator(op));
                Destroy(card.transform.Find("Label").gameObject);

                var portrait = UIFactory.MakeRect("Portrait", card.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(85, 20), new Vector2(130, 130));
                var img = UIFactory.AddImage(portrait, Color.white, ProceduralArt.SoldierBody(op.Look));
                portrait.localRotation = Quaternion.Euler(0, 0, 90f); // face up
                img.preserveAspect = true;

                var name = UIFactory.Label("Name", card.transform, $"<b>{op.Callsign}</b>", 30, TextAnchor.UpperLeft, UIFactory.TextMain,
                    new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(170, -16), new Vector2(350, 40));
                UIFactory.Label("Role", card.transform, $"{op.RoleName.ToUpperInvariant()}  ·  {op.FullName}", 17, TextAnchor.UpperLeft, UIFactory.Frame,
                    new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(170, -56), new Vector2(350, 26));
                var ab = UIFactory.Label("Ability", card.transform, op.Ability, 18, TextAnchor.UpperLeft, UIFactory.TextDim,
                    new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(170, -88), new Vector2(345, 110));
                ab.horizontalOverflow = HorizontalWrapMode.Wrap;
                UIFactory.Label("Kit", card.transform,
                    $"{WeaponCatalog.Primary(op.DefaultPrimary).displayName}  ·  colete {Loadout.ArmorName(op.DefaultArmor).ToLowerInvariant()}", 16, TextAnchor.LowerLeft, UIFactory.Olive,
                    new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, 14), new Vector2(500, 24));

                opCards.Add(new KeyValuePair<Outline, OperatorDefinition>(card.GetComponent<Outline>(), op));
            }
            SelectOperator(selectedOp);

            UIFactory.MakeButton("Back", b, "VOLTAR", 26, C, new Vector2(-300, -440), new Vector2(260, 80), () => Show(title));
            UIFactory.MakeButton("Next", b, "<b>EQUIPAMENTO ▸</b>", 28, C, new Vector2(300, -440), new Vector2(360, 80), () =>
            {
                current = Loadout.Default(selectedOp);
                RefreshLoadout();
                Show(loadout);
            });
        }

        void SelectOperator(OperatorDefinition op)
        {
            selectedOp = op;
            foreach (var kv in opCards) Highlight(kv.Key, kv.Value == op);
        }

        static void Highlight(Outline o, bool on)
        {
            o.effectColor = on ? UIFactory.Frame : new Color(0.35f, 0.35f, 0.3f, 0.6f);
            o.effectDistance = on ? new Vector2(4f, -4f) : new Vector2(1.5f, -1.5f);
        }

        void BuildLoadout()
        {
            loadout = Screen("Loadout");
            Transform b = Body(loadout);
            loadoutHeader = Label(b, "", 40, UIFactory.Frame, new Vector2(0, 450), new Vector2(1400, 60));

            Row(b, "PRINCIPAL", 330, WeaponCatalog.Primaries, w => w.displayName, (w) => current.Primary = w, () => current.Primary);
            Row(b, "SECUNDÁRIA", 170, WeaponCatalog.Secondaries, w => w.displayName, (w) => current.Secondary = w, () => current.Secondary);
            Row(b, "COLETE", 10, new[] { ArmorType.Light, ArmorType.Medium, ArmorType.Heavy },
                a => $"{Loadout.ArmorName(a)}  <size=16>({Loadout.ArmorValue(a):0} · vel ×{Loadout.ArmorSpeed(a):0.00})</size>", a => current.Armor = a, () => current.Armor);
            Row(b, "TÁTICO", -150, new[] { TacticalType.Flashbang, TacticalType.Smoke },
                t => Loadout.TacticalName(t), t => current.Tactical = t, () => current.Tactical);

            loadoutInfo = Label(b, "", 20, UIFactory.TextDim, new Vector2(0, -290), new Vector2(1500, 90));

            UIFactory.MakeButton("Back", b, "VOLTAR", 26, C, new Vector2(-300, -440), new Vector2(260, 80), () => Show(operators));
            UIFactory.MakeButton("Next", b, "<b>BRIEFING ▸</b>", 28, C, new Vector2(300, -440), new Vector2(360, 80), () =>
            {
                RefreshBriefing();
                Show(briefing);
            });
        }

        void Row<T>(Transform parent, string label, float y, IList<T> options, Func<T, string> name, Action<T> set, Func<T> get)
        {
            Label(parent, label, 22, UIFactory.Olive, new Vector2(-780, y), new Vector2(220, 40), TextAnchor.MiddleLeft);
            float w = Mathf.Min(300f, 1400f / options.Count - 16f);
            for (int i = 0; i < options.Count; i++)
            {
                T opt = options[i];
                float x = -560 + w * 0.5f + i * (w + 16f);
                var btn = UIFactory.MakeButton(label + i, parent, name(opt), 20, C, new Vector2(x, y), new Vector2(w, 110), () =>
                {
                    set(opt);
                    RefreshLoadout();
                });
                btn.GetComponentInChildren<Text>().horizontalOverflow = HorizontalWrapMode.Wrap;
                kitButtons.Add(new KeyValuePair<Outline, object>(btn.GetComponent<Outline>(), opt));
            }
        }

        void RefreshLoadout()
        {
            if (current == null) return;
            loadoutHeader.text = $"EQUIPAMENTO  —  {current.Operator.Callsign}";
            foreach (var kv in kitButtons)
            {
                object v = kv.Value;
                bool on = ReferenceEquals(v, current.Primary) || ReferenceEquals(v, current.Secondary) ||
                          (v is ArmorType a && a == current.Armor) || (v is TacticalType t && t == current.Tactical);
                Highlight(kv.Key, on);
            }
            WeaponStats p = current.Primary, s = current.Secondary;
            loadoutInfo.text =
                $"<b>{p.displayName}</b>: {p.description}  ·  dano {p.damage * p.pellets:0} · {p.roundsPerMinute:0} RPM · carregador {p.magazineSize}\n" +
                $"<b>{s.displayName}</b>: {s.description}\n" +
                $"<b>{Loadout.TacticalName(current.Tactical)}</b> ×{current.TacticalCount}: " +
                (current.Tactical == TacticalType.Flashbang ? "atordoa todos os que a veem durante vários segundos." : "cria uma cortina que bloqueia a visão durante 16 s.");
        }

        void BuildBriefing()
        {
            briefing = Screen("Briefing");
            Transform b = Body(briefing);
            Label(b, "BRIEFING  —  OPERAÇÃO MEIA-NOITE", 42, UIFactory.Frame, new Vector2(0, 440), new Vector2(1500, 60));
            Label(b,
                "<b>LOCAL:</b> Edifício Kestrel (apartamentos e escritórios, um piso).\n" +
                "<b>SITUAÇÃO:</b> um grupo armado entrincheirou-se no edifício com vários reféns. Há outros civis lá dentro.\n" +
                "<b>REGRAS:</b> grita primeiro. Só dispara contra quem te ameaça. Quem se rende deve ser algemado. Matar quem se rendeu é uso de força não autorizado.\n" +
                "<b>OBJETIVOS:</b> neutralizar ou deter todos os suspeitos  ·  pôr todos os civis em segurança (algemados)  ·  sem baixas.\n" +
                "<b>DICAS:</b> algumas portas estão trancadas (usa ARROMBAR). Uma flashbang antes de entrar numa sala atordoa quem lá está. Os suspeitos podem fingir que se rendem.",
                22, UIFactory.TextMain, new Vector2(0, 170), new Vector2(1500, 380), TextAnchor.UpperLeft);
            briefingTeam = Label(b, "", 22, UIFactory.Olive, new Vector2(0, -110), new Vector2(1500, 90), TextAnchor.UpperLeft);
            Label(b,
                "TÁTIL: stick esq. mover (empurrar pouco = silencioso) · stick dir. apontar, mais de metade = disparar · GRITAR · USAR (manter para algemar)\n" +
                "PC: WASD · rato · F gritar · E usar · Q trocar arma · G tático · R recarregar · C seguir/manter · F1 controlos táteis",
                17, UIFactory.TextDim, new Vector2(0, -250), new Vector2(1500, 70), TextAnchor.UpperLeft);

            UIFactory.MakeButton("Back", b, "VOLTAR", 26, C, new Vector2(-300, -440), new Vector2(260, 80), () => Show(loadout));
            UIFactory.MakeButton("Go", b, "<b>INICIAR OPERAÇÃO</b>", 30, C, new Vector2(300, -440), new Vector2(420, 80), () =>
            {
                Hide();
                DeployRequested?.Invoke(current, Squad());
            });
        }

        List<OperatorDefinition> Squad()
        {
            var list = new List<OperatorDefinition>();
            foreach (var op in OperatorCatalog.All)
                if (op != current.Operator && list.Count < 4) list.Add(op);
            return list;
        }

        void RefreshBriefing()
        {
            var names = new List<string>();
            foreach (var op in Squad()) names.Add($"{op.Callsign} ({op.RoleName})");
            briefingTeam.text = $"<b>TU:</b> {current.Operator.Callsign} — {current.Primary.displayName} + {current.Secondary.displayName}, colete {Loadout.ArmorName(current.Armor).ToLowerInvariant()}, {Loadout.TacticalName(current.Tactical)} ×{current.TacticalCount}\n" +
                                $"<b>EQUIPA:</b> {string.Join("  ·  ", names)}";
        }

        void BuildReport()
        {
            report = Screen("Report");
            Transform b = Body(report);
            reportTitle = Label(b, "", 46, UIFactory.Frame, new Vector2(0, 430), new Vector2(1500, 70));
            reportGrade = Label(b, "", 180, UIFactory.TextMain, new Vector2(-520, 80), new Vector2(400, 260));
            reportBody = Label(b, "", 24, UIFactory.TextMain, new Vector2(200, 80), new Vector2(1000, 520), TextAnchor.MiddleLeft);
            UIFactory.MakeButton("Menu", b, "MENU", 26, C, new Vector2(-300, -440), new Vector2(260, 80), () => MenuRequested?.Invoke());
            UIFactory.MakeButton("Retry", b, "<b>REPETIR</b>", 30, C, new Vector2(300, -440), new Vector2(360, 80), () => RetryRequested?.Invoke());
        }

        public void ShowReport(MissionDirector.Report r)
        {
            reportTitle.text = r.Success ? "OPERAÇÃO CONCLUÍDA" : $"OPERAÇÃO FALHADA  —  {r.FailReason}";
            reportGrade.text = r.Grade;
            reportGrade.color = r.Grade == "S" || r.Grade == "A" ? new Color(0.5f, 0.9f, 0.55f) : r.Grade == "F" ? UIFactory.Danger : UIFactory.Frame;
            int t = Mathf.FloorToInt(r.Seconds);
            reportBody.text =
                $"Suspeitos detidos: <b>{r.SuspectsArrested}</b> / {r.SuspectsTotal}\n" +
                $"Suspeitos neutralizados: <b>{r.SuspectsKilled}</b>" + (r.UnjustifiedKills > 0 ? $"  <color=#e0553f>({r.UnjustifiedKills} sem justificação)</color>" : "") + "\n" +
                $"Civis em segurança: <b>{r.CiviliansRescued}</b> / {r.CiviliansTotal}\n" +
                (r.CiviliansKilledByPolice > 0 ? $"<color=#e0553f>Civis mortos pela polícia: {r.CiviliansKilledByPolice}</color>\n" : "") +
                (r.CiviliansKilledBySuspects > 0 ? $"Civis mortos por suspeitos: {r.CiviliansKilledBySuspects}\n" : "") +
                $"Agentes abatidos: <b>{r.OfficersDown}</b>\n" +
                $"Tempo: {t / 60:00}:{t % 60:00}\n\n" +
                $"PONTUAÇÃO  <b>{r.Score}</b> / {r.MaxScore}";
            Show(report);
        }

        /// <summary>Skip straight to the mission with a previous loadout (REPETIR).</summary>
        public void QuickDeploy(Loadout l)
        {
            current = l;
            Hide();
            DeployRequested?.Invoke(current, Squad());
        }
    }
}
