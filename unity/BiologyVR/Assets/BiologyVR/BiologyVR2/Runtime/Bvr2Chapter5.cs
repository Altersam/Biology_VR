using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>Chapter 5: defend the artery, find the antibody key, identify a marked wall cell,
    /// then finish the last wave with two ranged tools and allied neutrophils.</summary>
    public sealed class Bvr2Chapter5 : Bvr2ChapterBase
    {
        public override int Number => 5;
        public override string Title => "Очаг";

        public float startS = 2140f, arenaS = 2197f, focusAngle = 250f;
        public List<Bvr2WallCell> cells = new List<Bvr2WallCell>();
        public List<Bvr2TKiller> killers = new List<Bvr2TKiller>();
        public Bvr2KeyPuzzle key;

        public float KeyProgress { get; private set; }
        public float PeakTemp { get; private set; }
        public int HealthyHit { get; private set; }
        public int DigestedViruses { get; private set; }
        public int GreenShots { get; private set; }
        public int VioletViruses { get; private set; }
        public Bvr2WallCell MarkedCell { get; private set; }
        public bool WallScanned { get; private set; }
        public int WallHits { get; private set; }
        public int Wave { get; private set; }
        public int SpawnedViruses { get; private set; }
        public int ConvertedCells
        {
            get { int count = 0; foreach (var cell in cells) if (cell && cell.InfectedByLanding) count++; return count; }
        }
        public int Phase { get; private set; }
        public override string StatusLine => base.StatusLine + $" · key {KeyProgress:F2} · alive {(Imm ? Imm.AliveViruses : 0)} · spots {(Imm ? Imm.SpotCount : 0)} · infectedCells {AliveInfected} · load {game.organism.viralLoad:F2} · t {game.organism.temperature:F1} · peak {PeakTemp:F1} · healthyHit {HealthyHit} · keyMistakes {(key ? key.Mistakes : 0)} · digested {DigestedViruses} · greenShots {GreenShots} · violet {VioletViruses} · wave {Wave} · spawned {SpawnedViruses} · wallScan {WallScanned} · wallHits {WallHits} · {(game.blaster ? game.blaster.StatusLine : "")}";

        Bvr2Immune Imm => game.immune;
        Transform board; bool hooked; float ambientBefore = -1;
        int AliveInfected { get { int n = 0; foreach (var c in cells) if (c && c.InfectedAlive) n++; return n; } }

        Bvr2SideBranch sideBranch;
        void Start() { if (!Running) HideProps(); }

        void HideProps()
        {
            if (sideBranch)
            {
                game.blood.SideBranch = null;
                sideBranch.gameObject.SetActive(false);
                Destroy(sideBranch.gameObject);
                sideBranch = null;
            }
            foreach (var c in cells) if (c) c.gameObject.SetActive(false);
            foreach (var k in killers) if (k) k.gameObject.SetActive(false);
            if (key) key.Hide();
        }

        protected override void ResetProps()
        {
            ResetShared();
            HideProps();
            if (board) Destroy(board.gameObject);
            if (game.abilities) { game.abilities.signalUnlocked = false; game.abilities.SetMode(Bvr2Abilities.Mode.Attract, false); }
            game.bioTool.locked = false; game.swimmer.frozen = false;
            if (game.blaster) { game.blaster.SetActive(false); game.blaster.SetWallTarget(null); game.blaster.specific = false; }
            game.scanner.locked = false;
            if (game.blaster) game.blaster.autoplay = false;
            RestoreBlood();
            if (ambientBefore > 0) { game.environment.ambientStrength = ambientBefore; ambientBefore = -1; }
            for (int i = 0; i < Imm.phagocytes.Count; i++) if (Imm.phagocytes[i]) { Imm.phagocytes[i].tint = new Color(0, 0, 0, 0); Imm.phagocytes[i].transform.localScale = Vector3.one; }
            KeyProgress = 0; PeakTemp = 36.6f; HealthyHit = 0; DigestedViruses = GreenShots = VioletViruses = 0;
            Wave = SpawnedViruses = WallHits = Phase = 0; MarkedCell = null; WallScanned = false;
            sourceCursor = expeditedSpawns = 0; showedLandingHint = false;
        }

        void Hook()
        {
            if (hooked) return; hooked = true;
            Imm.OnKilled += (virus, byPlayer) =>
            {
                if (!Running || byPlayer || !virus.PlayerDefeated) return;
                DigestedViruses++;
                if (virus.armored) VioletViruses++; else GreenShots++;
            };

        }

        void Update()
        {
            if (!Running) return;
            var o = game.organism;
            // infected wall cells keep the viral load (and the fever) up
            if (Phase < 5) o.viralLoad = Mathf.Max(o.viralLoad, AliveInfected > 0 ? 0.58f : 0.30f);
            PeakTemp = Mathf.Max(PeakTemp, o.temperature);
            if (Phase == 3 && MarkedCell && MarkedCell.InfectedAlive && !game.KnowledgeBusy)
            {
                Vector3 target = MarkedCell.MarkedAimPoint;
                game.blood.SetFocus(target, 2.2f, 20f);
                bool outsideSight = Vector3.Angle(game.rig.head.transform.forward, target - game.Head) > 12f;
                Hud.SetCompass(outsideSight ? target : (Vector3?)null, "Т-метки");
            }
            // fever: a hot, trembling rim of the view
            if (!game.sync.Active)
            {
                float fever = Mathf.Clamp01((o.temperature - 37.4f) / 2f);
                game.rig.SetOverlay(new Color(1f, 0.45f, 0.15f, 1f), fever * 0.42f + fever * 0.06f * Mathf.Sin(Time.time * 23f) * Mathf.Sin(Time.time * 7f));
            }
            if (Time.frameCount % 15 == 0) Hud.SetCounters($"ЗНАНИЯ {game.codex.FoundIn(5)}/{game.codex.CountIn(5)}", $"УНИЧТОЖЕНО {Imm.Killed}");
        }

        // ---------------- the chapter -------------------------------------------------------
        protected override IEnumerator Run()
        {
            ResetProps(); Hook();
            if (key) key.ResetScore();
            var o = game.organism; o.ResetState();
            Hud.showTemperature = true;
            game.scanner.locked = false;
            game.bioTool.locked = true;
            game.abilities.impulseUnlocked = false;
            Imm.replicate = false;
            SetupCells();
            // the fork: the mouth of a side branch opens in the wall opposite the focus
            var env = game.environment;
            env.windowOn = true; env.windowS = arenaS + 16f; env.windowAngle01 = Mathf.Repeat(focusAngle + 180f, 360f) / 360f;
            env.windowHalfLength = 2.85f; env.windowHalfAngle01 = 0.034f; env.windowRagged = 0f; env.windowSlit = true; env.windowEdge = new Color(0.22f, 0.055f, 0.065f, 1f);
            sideBranch = Bvr2SideBranch.Create(transform, game.vessel, env);
            game.blood.SideBranch = sideBranch;
            o.viralLoad = 0.55f; o.temperature = 38.1f;
            game.sound.Mood("tension");
            if (startBeat <= 0) yield return Intro();
            else
            {
                Arrive(startBeat <= 1 ? arenaS - 22f : arenaS - 6f); Prof.Appear(true);
                if (startBeat >= 2) game.codex.Discover("infected");
                if (startBeat >= 2) DeployAllies();
                if (startBeat >= 3) { game.codex.Discover("neutrophil"); KeyProgress = 1f; }
                if (startBeat >= 4) { game.codex.Discover("specificity"); game.antibodies.specific = true; }
                if (startBeat >= 6)
                {
                    game.codex.Discover("tkiller"); game.codex.Discover("apoptosis"); o.viralLoad = 0.35f;
                    WallScanned = true; WallHits = Bvr2WallCell.RequiredWallHits;
                }
                if (startBeat >= 8) { o.viralLoad = 0f; Phase = 6; }
            }
            game.swimmer.regionMin = arenaS - 24f; game.swimmer.regionMax = arenaS + 22f;
            Imm.sMin = game.swimmer.regionMin + 1.5f; Imm.sMax = game.swimmer.regionMax - 1.5f;
            if (startBeat <= 1) yield return Scan();
            if (startBeat <= 2) yield return Hold();
            if (startBeat <= 3) yield return Key();
            if (startBeat <= 5) yield return MarkedWall();
            if (startBeat <= 6) yield return Surge();
            if (startBeat <= 7) yield return Victory();
            yield return Debrief();
        }

        void SetupCells()
        {
            // Two mature seed cells flank the scan objective. Four initially healthy cells
            // can be seeded by live particles during a wave. The story target stays independent.
            float[] ds = { -9f, -3f, 3f, 9f }; float[] da = { -24f, 0f, 24f };
            for (int i = 0; i < cells.Count && i < ds.Length * da.Length; i++)
            {
                var c = cells[i]; if (!c) continue;
                bool target = i == 4;
                bool violet = i == 2 || i == 9;
                bool source = i == 0 || violet;
                bool susceptible = i == 1 || i == 3 || i == 7 || i == 10;
                if (target && startBeat < 6) MarkedCell = c;
                c.Setup(game.vessel, Imm, game.fx, game.sound, arenaS + ds[i / 3] + (i % 2) * 0.8f, focusAngle + da[i % 3] + ((i / 3) % 2) * 5f, source || target, source, violet, susceptible);
                var sc = c.GetComponent<Bvr2Scannable>(); if (sc) sc.scannable = c == MarkedCell;
                if ((target && startBeat >= 6) || (source && startBeat >= 7)) c.gameObject.SetActive(false);
            }
        }

        void DeployAllies()
        {
            var head = game.rig.head.transform;
            Imm.Deploy(3, head);
            for (int i = 0; i < Imm.phagocytes.Count; i++) if (Imm.phagocytes[i]) { Imm.phagocytes[i].tint = new Color(0.86f, 0.82f, 1f, 1f); Imm.phagocytes[i].transform.localScale = Vector3.one * 0.72f; }
        }

        IEnumerator Intro()
        {
            Beat = 0; Phase = 0;
            Arrive(startS, 1.2f);
            game.sound.Play("SFX_Transition", 0.9f);
            Hud.Title("ГЛАВА 5 · ОЧАГ", "финальная битва с вирусами", 4f);
            Prof.Appear(true);
            yield return Wait(2.5f);
            Objective("Плыви к очагу");
            yield return Say("Вот он, очаг инфекции: стенка у развилки заражена, и из её клеток выходят новые вирусы. Температура 38 и растёт.", Mood.Serious);
            if (autoplay) Arrive(arenaS - 22f, 0.4f);
            float t = 0;
            while (game.PlayerS < arenaS - 26f)
            {
                t += Time.deltaTime;
                if (t > 6f) Hud.SetCompass(cells[0].transform.position, "очаг");
                yield return null;
            }
            Hud.SetCompass(null, null);
        }

        IEnumerator Scan()
        {
            Beat = 1; Phase = 0;
            Objective("Отсканируй раздутую клетку стенки");
            Prompt("Левый курок — сканировать", "ПКМ / F — сканировать");
            yield return Say("Отсканируй раздутую клетку — посмотрим, что с ней.", Mood.Neutral);
            var target = MarkedCell;
            game.scanner.BeginObjective(44f, "infected");
            while (game.scanner.NeedsScan("infected"))
            {
                if (target) Hud.SetCompass(Vector3.Angle(game.rig.head.transform.forward, target.transform.position - game.Head) > 30f ? target.transform.position : (Vector3?)null, "клетка");
                if (autoplay && target) game.scanner.ForceScan("infected", target.transform.position);
                yield return null;
            }
            Hud.SetCompass(null, null); NoPrompt();
            Objective("Заражённая клетка опознана");
            yield return WaitKnowledge();
        }

        // ---------------- phase 1: hold ------------------------------------------------------
        IEnumerator Hold()
        {
            Beat = 2; Phase = 1;
            if (Imm.phagocytes.Count > 0 && !Imm.phagocytes[0].gameObject.activeSelf) DeployAllies();
            Objective("Нейтрофилы прибыли к очагу");
            game.Reveal("neutrophil", game.Head + game.rig.head.transform.forward * 2.2f);
            yield return WaitKnowledge();
            Objective("Сканер и BioTool переходят в режим стрельбы");
            yield return Say(ScannerBrief, Mood.Neutral);
            Objective("Фиолетовый вирус выдерживает три попадания");
            yield return Say(ArmourBrief, Mood.Serious);
            BeginCombat();
            yield return FightWave(1);
            Hud.Toast("Первая волна отбита", Bvr2Style.Good, 1.4f);
            yield return Wait(1.5f);
            yield return FightWave(2);
            yield return FinishCombat();
            KeyProgress = 1f;
            game.sound.Play("SFX_Reveal", 0.8f);
        }

        const string ScannerBrief = "В левой руке — сканер. Новый режим — Сигнал. В правой — BioTool. Теперь он стреляет антителами.";
        const string ArmourBrief = "Ёжик! Держи курок.";
        const string WallScanBrief = "Заражённые клетки выставили флажки. Отсканируй раздутую клетку.";
        const string WallFireBrief = "Целься и жми курок!";

        float shooterDensity = -1f;
        void RestoreBlood()
        {
            game.blood.ClearFocus();
            if (shooterDensity >= 0) { game.blood.density = shooterDensity; shooterDensity = -1f; }
        }

        void BeginCombat()
        {
            game.swimmer.frozen = false;
            Imm.playerFightsViruses = true;
            game.antibodies.unlocked = false;
            game.scanner.BeginObjective();
            game.scanner.locked = game.bioTool.locked = true;
            game.blaster.autoplay = autoplay;
            game.blaster.SetActive(true);
            Hud.CommCompact = true;
        }

        void EndGuns()
        {
            game.blaster.SetActive(false);
            game.blaster.autoplay = false;
            Hud.SetCompass(null, null); NoPrompt();
        }

        // Every wave has a fixed budget. The last target stays available until the player clears it.
        IEnumerator FightWave(int wave)
        {
            if (shooterDensity < 0) shooterDensity = game.blood.density;
            game.blood.density = shooterDensity * 0.65f;
            foreach (var cell in cells) if (cell && cell.isActiveAndEnabled) cell.ShowSource(true);
            Wave = wave;
            int size = wave == 3 ? 50 : 10 * wave;
            int maxLive = 2 + 2 * wave;
            expeditedSpawns = 0;
            Hud.Title($"ВОЛНА {wave} / 3", $"{size} вирусов · фиолетовый выдерживает три попадания", 2f);
            Objective($"Волна {wave} / 3");
            Prompt("Левый курок — сигнал сканера · правый — огонь BioTool", "ПКМ / F — сигнал сканера · ЛКМ — огонь BioTool");
            int issued = 0;
            float next = 0f;
            while (issued < size || Imm.AliveViruses > 0)
            {
                if (Bvr2Pause.Active) { yield return null; continue; }
                next -= Time.deltaTime;
                if (issued < size && (next <= 0f || expeditedSpawns > 0) && Imm.AliveViruses < maxLive)
                {
                    // Each group of five has three greens and two armoured purples.
                    bool violet = issued % 5 == 0 || issued % 5 == 3;
                    var virus = SpawnFromCell(violet);
                    if (virus)
                    {
                        if (!violet && (issued % 10 == 1 || issued % 10 == 7)) RouteToHealthyCell(virus);
                        issued++; SpawnedViruses++;
                        if (expeditedSpawns > 0) expeditedSpawns--;
                        next = autoplay ? 0.45f : 1.43f - wave * 0.18f;
                    }
                }
                int remaining = size - issued + Imm.AliveViruses;
                if (wave <= 2) KeyProgress = Mathf.Clamp01((SpawnedViruses - Imm.AliveViruses) / 30f);
                Hud.SetObjective($"Волна {wave} / 3 · осталось {remaining}");
                var target = Imm.NearestVirus(game.Head, 90f, false, false);
                bool behind = target && Vector3.Angle(game.rig.head.transform.forward, target.transform.position - game.Head) > 32f;
                Hud.SetCompass(behind ? target.transform.position : (Vector3?)null, target && target.armored ? "фиолетовый" : "вирус");
                yield return null;
            }
        }

        IEnumerator FinishCombat()
        {
            EndGuns();
            foreach (var cell in cells) if (cell && cell.isActiveAndEnabled) cell.ShowSource(false);
            if (Imm.AwaitingDigestion)
            {
                Objective("Нейтрофилы собирают обезвреженные вирусы");
                while (Imm.AwaitingDigestion) yield return null;
            }
            Imm.playerFightsViruses = false;
            Hud.CommCompact = false;
        }

        int sourceCursor, expeditedSpawns;
        bool showedLandingHint;
        Bvr2Virus SpawnFromCell(bool violet)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                int index = (sourceCursor + i) % cells.Count;
                var cell = cells[index];
                if (!cell || !cell.CanBud) continue;
                sourceCursor = index + 1;
                return cell.BudVirus(violet);
            }
            return null;
        }

        void RouteToHealthyCell(Bvr2Virus virus)
        {
            Bvr2WallCell nearest = null;
            float distance = float.PositiveInfinity;
            foreach (var cell in cells)
            {
                if (!cell || !cell.CanReceiveInfection) continue;
                bool reserved = false;
                foreach (var other in Imm.viruses)
                    if (other.gameObject.activeSelf && other.Alive && other.LandingTarget == cell) { reserved = true; break; }
                float d = (cell.transform.position - virus.transform.position).sqrMagnitude;
                if (!reserved && d < distance) { distance = d; nearest = cell; }
            }
            if (!nearest) return;
            virus.ApproachCell(nearest);
            if (!showedLandingHint)
            {
                showedLandingHint = true;
                Hud.Toast("Перехвати зелёный вирус, прежде чем он коснётся стенки", Bvr2Style.Knowledge, 3f);
            }
        }

        // ---------------- phase 2: the key -------------------------------------------------
        IEnumerator Key()
        {
            Beat = 3; Phase = 2;
            var head = game.rig.head.transform;
            Vector3 horizontal = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (horizontal.sqrMagnitude < 0.01f) horizontal = game.rig.transform.forward;
            Vector3 direction = Vector3.RotateTowards(horizontal.normalized, head.forward, 35f * Mathf.Deg2Rad, 0f);
            Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
            Vector3 puzzlePosition = head.position + facing * new Vector3(0f, -0.07f, 0.85f);
            game.swimmer.frozen = true;
            game.abilities.signalUnlocked = false;
            Bvr2Time.SlowMo(0.08f, 900f);
            Bvr2Environment.Current?.SetFocus(true);
            game.blood.SetFocus(puzzlePosition, 0.8f);
            Hud.TopHidden = false;
            key.Show(game.rig.transform, puzzlePosition, facing);
            key.InputReady = false;
            Hud.SetObjective(""); NoPrompt();
            Step = "Подбери антитело";
            yield return Say("Сканер поймал ёжика! Поверни вирион так, чтобы шип с таким же кончиком, как у антитела, смотрел на антитело, — и пристыкуй.", Mood.Neutral);
            key.InputReady = true;
            float autoT = 0; int autoStep = 0;
            bool explainedMismatch = false;
            while (!key.Done)
            {
                if (autoplay)
                {
                    autoT += Time.deltaTime;
                    if (autoT > 0.3f)
                    {
                        autoT = 0;
                        if (autoStep == 0) { key.AutoAlignWrong(); key.TryDock(); } // check the bounce once
                        else { key.AutoAlign(); key.TryDock(); }
                        autoStep++;
                    }
                }
                if (!autoplay && !explainedMismatch && key.Mistakes > 0 && key.Locks == 0 && !Prof.Busy)
                {
                    explainedMismatch = true;
                    Prof.Say("Этот кончик не подходит. Ищи шип с колечком — как на концах антитела.", Mood.Neutral);
                }
                yield return null;
            }
            game.sound.Play("SFX_Success_Step", 1f);
            for (float w = 0; w < (autoplay ? 0.1f : 0.8f); w += Time.deltaTime) yield return null;
            key.Hide(); NoPrompt();
            Bvr2Time.Release(); game.swimmer.frozen = false;
            Bvr2Environment.Current?.SetFocus(false); game.blood.ClearFocus();
            game.antibodies.specific = true;
            Hud.Toast("+ СПЕЦИФИЧЕСКИЕ АНТИТЕЛА", Bvr2Style.Knowledge, 2.8f);
            yield return WaitKnowledge();
            game.Reveal("specificity", game.Head + game.rig.head.transform.forward * 2f);
            yield return WaitKnowledge();
            // predict before the traitors
            if (autoplay) game.question.ForcedChoice = 0;
            yield return game.question.Ask("Как остановить вирус, который уже размножается внутри клетки?", new[] { "уничтожить заражённую клетку", "пометить её антителами", "поднять температуру ещё выше" }, 0);
            bool right = game.question.LastChoice == 0; if (right) CorrectPredictions++;
            yield return Say(right ? "Правильно! Антитела внутрь клетки не пролезают — тут нужны Т-киллеры." : "Антитела внутрь клетки не достают. Заражённую клетку надо уничтожить — это работа Т-киллеров.", right ? Mood.Smile : Mood.Neutral);
        }

        IEnumerator MarkedWall()
        {
            Beat = 5; Phase = 3;
            var cell = MarkedCell;
            var head = game.rig.head.transform;
            Vector3[] slots = { new(-3.2f, -1.2f, 5.5f), new(3.2f, -1f, 6f) };
            for (int i = 0; i < killers.Count; i++)
            {
                var ally = killers[i]; if (!ally) continue;
                ally.transform.position = head.position - head.forward * 6f + head.right * i;
                ally.Init(game.vessel, head, slots[i % slots.Length], game.fx);
            }
            cell.ShowMarkedTarget();
            Hud.CommCompact = false;
            Objective("Найди на стенке клетку с Т-метками");
            yield return Say(WallScanBrief, Mood.Serious);
            game.scanner.locked = false;
            game.scanner.BeginInspection(48f, "infected");
            Objective("Отсканируй фиолетовую клетку с Т-метками");
            Prompt("Удерживай левый курок на клетке", "Удерживай ПКМ / F на клетке");
            while (game.scanner.NeedsScan("infected"))
            {
                if (autoplay) game.scanner.ForceScan("infected", cell.MarkedAimPoint);
                yield return null;
            }
            WallScanned = true;
            game.scanner.BeginObjective(); game.scanner.locked = true;
            Hud.SetCompass(null, null); NoPrompt();
            Objective("Клетка с Т-метками опознана");
            game.Reveal("tkiller", cell.MarkedAimPoint);
            yield return WaitKnowledge();
            Objective($"Клетка опознана · требуется {Bvr2WallCell.RequiredWallHits} попаданий");
            yield return Say(WallFireBrief, Mood.Serious);
            cell.ArmMarkedTarget();
            BeginCombat(); game.blaster.SetWallTarget(cell);
            Objective("Активируй Т-метки серией попаданий");
            Prompt("Наведи сканер или BioTool и удерживай курок", "Наведи прицел и удерживай ПКМ или ЛКМ");
            // T cells converge on the marked site. Only the player's completed burst removes it.
            foreach (var ally in killers) if (ally) ally.SendTo(cell.MarkedAimPoint, null);
            while (cell.InfectedAlive)
            {
                Hud.SetObjective($"Наведение Т-киллеров · попадания {cell.WallHits} / {Bvr2WallCell.RequiredWallHits}");
                yield return null;
            }
            WallHits = cell.WallHits;
            game.blood.ClearFocus();
            EndGuns(); game.blaster.SetWallTarget(null);
            Imm.playerFightsViruses = false; Hud.CommCompact = false;
            Imm.autoEatDebris = true; Imm.debrisFade = 12f;
            Objective("Заражённая клетка обезврежена");
            game.Reveal("apoptosis", cell.MarkedAimPoint);
            yield return WaitKnowledge();
            yield return Say("Очаг почти погас! Но он готовит последний выброс…", Mood.Surprised);
        }

        IEnumerator Surge()
        {
            Beat = 6; Phase = 4;
            game.sound.Play("BVR2_Alarm", 0.45f);
            yield return Say("Держись! Последняя волна — самая плотная.", Mood.Serious);
            BeginCombat();
            yield return FightWave(3);
            yield return FinishCombat();
            game.scanner.locked = game.bioTool.locked = false;
        }

        // ---------------- victory ---------------------------------------------------------------
        IEnumerator Victory()
        {
            Beat = 7; Phase = 5;
            var o = game.organism;
            // the last virions are neutralised in slow motion; allies finish the remaining infected cells
            Bvr2Time.SlowMo(0.25f, autoplay ? 0.3f : 2.2f);
            Imm.replicate = false;
            foreach (var cell in cells) if (cell && cell.isActiveAndEnabled && cell.VirusSource) cell.Hit();
            int guard = 0; while (Imm.SpotCount > 0 && guard++ < 50) { var sp = Imm.NearestSpot(game.Head, 200f); if (!sp.HasValue || !Imm.KillSpotNear(sp.Value, 0.5f)) break; }
            game.sound.Play("BVR2_Victory", 1f);
            game.sound.Mood("recovery");
            Hud.Title("ОЧАГ ПОГАШЕН", "вирусная нагрузка падает", 3f);
            if (ambientBefore < 0) ambientBefore = game.environment.ambientStrength;
            Objective("Стенка восстанавливается");
            float t = 0; float load0 = o.viralLoad;
            while (t < (autoplay ? 0.5f : 4f))
            {
                t += Time.deltaTime; float k = Mathf.Clamp01(t / (autoplay ? 0.5f : 4f));
                o.viralLoad = Mathf.Lerp(load0, 0f, k);
                game.environment.ambientStrength = Mathf.Lerp(ambientBefore, ambientBefore * 1.45f, Mathf.Sin(k * Mathf.PI * 0.5f)); // the wall brightens
                yield return null;
            }
            o.viralLoad = 0;
            Imm.ClearSpots(); RestoreBlood();
            foreach (var v in Imm.viruses) if (v.gameObject.activeSelf && v.debris) { game.fx.Burst(v.transform.position, Bvr2Style.Good, 4, 0.6f, 0.04f, 0.4f); v.gameObject.SetActive(false); }
            game.Reveal("memory", game.Head + game.rig.head.transform.forward * 2f);
            yield return WaitKnowledge();
            foreach (var k in killers) if (k) k.gameObject.SetActive(false);
            Imm.DismissPhagocytes();
            game.swimmer.regionMin = game.swimmer.regionMax = 0; Imm.sMin = Imm.sMax = 0;
            yield return Say("Температура пошла вниз. Иммунитет победил — и, что важнее, запомнил врага в лицо.", Mood.Smile);
        }

        IEnumerator Debrief()
        {
            Beat = 8; Phase = 6;
            Objective("Глава 5 пройдена");
            bool precise = HealthyHit == 0 && (key ? key.Mistakes : 0) <= 1;
            bool body = PeakTemp < 39.0f;
            Stars = 1 + (precise ? 1 : 0) + (body ? 1 : 0);
            string[] heads = { "ДВА ОРУЖИЯ ИММУНИТЕТА", "СПЕЦИФИЧНОСТЬ", "ПАМЯТЬ И ПРИВИВКИ" };
            string[] bodies = {
                "антитела — против вирусов в крови\nТ-киллеры — против заражённых клеток\nфагоциты (нейтрофилы, макрофаги)\nубирают остатки",
                "одно антитело — один эпитоп,\nкак ключ к замку\nподобрать нужное — дело нескольких\nдней, поэтому болезнь длится",
                "остаются клетки памяти\nповторная встреча — быстрый ответ\nпрививка учит иммунитет заранее" };
            string why = $"★ глава пройдена   {(precise ? "★" : "☆")} точно: здоровые клетки целы, ключ почти без ошибок   {(body ? "★" : "☆")} температура не выше 39 °C (было {PeakTemp:0.0} °C)";
            board = ShowBoard("ГЛАВА 5 · ОЧАГ — ПРОЙДЕНА", Stars, heads, bodies, why);
            yield return BoardIn(board);
            yield return Say(Stars == 3 ? "Три звезды! О такой обороне иммунологи пишут статьи." : "Очаг погашен! А за всеми звёздами — ещё один заход, если хватит духу.", Mood.Smile);
            yield return WaitContinue();
            yield return BoardOut(board);
            if (autoplay) game.question.ForcedChoice = 0;
            yield return game.question.Ask("Почему той же болезнью второй раз часто не болеют?", new[] { "остаются клетки памяти", "вирус исчезает навсегда", "кровь становится горячее" }, 0, "ПРОВЕРЬ СЕБЯ");
            yield return Say(game.question.LastChoice == 0 ? "Именно! На этой памяти и держатся прививки." : "Нет: остаются клетки памяти — иммунитет узнаёт вирус сразу. На этом основаны прививки.", Mood.Neutral);
            Finished = true;
            Objective("Глава 5 пройдена");
            if (autoplay) yield break;
            if (board) { Destroy(board.gameObject); board = null; }
            yield return WhatNext("Очаг погашен. Плавай сколько хочешь.");
        }

        // ---------------- debug hooks -------------------------------------------------------
        public void DebugLookAtFork() { float ss = arenaS + 16f; game.rig.LookAt(game.vessel.PointAt(ss, game.vessel.Radius(ss), focusAngle + 180f)); }
        public void DebugLookAtFocus() { if (cells.Count > 4 && cells[4]) game.rig.LookAt(cells[4].transform.position); }
        public void DebugLookAtNearest() { var v = Imm.NearestVirus(game.Head, 80f, false); if (v) game.rig.LookAt(v.transform.position); }
        public void DebugLookAtKey() { game.rig.LookAt(game.Head + game.rig.head.transform.forward); }
        public void DebugKeyAlign() { if (key) key.AutoAlign(); }
        public void DebugAutoplay(int on) { if (game.blaster) game.blaster.autoplay = on != 0; }
        public void DebugSpawn(int n) { expeditedSpawns = Mathf.Clamp(n, 0, 50); }
        public void DebugSignalCell(int i) { if (i >= 0 && i < cells.Count && cells[i]) Imm.Signal(cells[i].transform.position + cells[i].transform.up * 1.4f, false); }
        public void DebugFlags(bool on) { foreach (var c in cells) if (c) c.flagsShown = on; }
    }
}
