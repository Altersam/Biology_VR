using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>Identify the virus, fit a specific antibody and clear the infection focus.</summary>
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
        public Bvr2Scannable Specimen { get; private set; }
        public bool SpecimenScanned { get; private set; }
        public int ExtraViruses { get; private set; }
        public int WallHits { get; private set; }
        public int Wave { get; private set; }
        public int SpawnedViruses { get; private set; }
        public int ConvertedCells
        {
            get { int count = 0; foreach (var cell in cells) if (cell && cell.InfectedByLanding) count++; return count; }
        }
        public int Phase { get; private set; }
        public override string StatusLine => base.StatusLine + $" · key {KeyProgress:F2} · alive {(Imm ? Imm.AliveViruses : 0)} · spots {(Imm ? Imm.SpotCount : 0)} · infectedCells {AliveInfected} · load {game.organism.viralLoad:F2} · t {game.organism.temperature:F1} · peak {PeakTemp:F1} · healthyHit {HealthyHit} · keyMistakes {(key ? key.Mistakes : 0)} · digested {DigestedViruses} · greenShots {GreenShots} · violet {VioletViruses} · wave {Wave} · spawned {SpawnedViruses} · specimen {SpecimenScanned} · extra {ExtraViruses} · wallHits {WallHits} · {(game.blaster ? game.blaster.StatusLine : "")}";

        Bvr2Immune Imm => game.immune;
        Transform board; bool hooked; float ambientBefore = -1;
        public int AliveInfected { get { int n = 0; foreach (var c in cells) if (c && c.InfectedAlive) n++; return n; } }

        Bvr2SideBranch sideBranch;
        void Start() { if (!Running) HideProps(); }

        void HideProps()
        {
            if (Specimen) { Specimen.gameObject.SetActive(false); Destroy(Specimen.gameObject); Specimen = null; }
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
            if (game.blaster) { game.blaster.SetActive(false); game.blaster.SetCombatCells(null); game.blaster.SetWallTarget(null); game.blaster.specific = false; }
            game.scanner.locked = false;
            if (game.blaster) game.blaster.autoplay = false;
            RestoreBlood();
            if (ambientBefore > 0) { game.environment.ambientStrength = ambientBefore; ambientBefore = -1; }
            for (int i = 0; i < Imm.phagocytes.Count; i++) if (Imm.phagocytes[i]) { Imm.phagocytes[i].tint = new Color(0, 0, 0, 0); Imm.phagocytes[i].transform.localScale = Vector3.one; }
            KeyProgress = 0; PeakTemp = 36.6f; HealthyHit = 0; DigestedViruses = GreenShots = VioletViruses = 0;
            Wave = SpawnedViruses = ExtraViruses = WallHits = Phase = 0; SpecimenScanned = false;
            sourceCursor = expeditedSpawns = 0; showedLandingHint = false;
        }

        void Hook()
        {
            if (hooked) return; hooked = true;
            game.blaster.OnWallHit += GuideKiller;
            Imm.OnKilled += (virus, byPlayer) =>
            {
                if (!Running || byPlayer || !virus.PlayerDefeated) return;
                DigestedViruses++;
                if (virus.armored) VioletViruses++; else GreenShots++;
            };

        }

        void GuideKiller(Bvr2WallCell cell, int hits)
        {
            if (!Running) return;
            WallHits++;
            if (hits != 1) return;
            var ally = killers.Find(k => k && k.isActiveAndEnabled && k.Free);
            if (ally) ally.SendTo(cell.MarkedAimPoint, null);
        }

        void Update()
        {
            if (!Running) return;
            var o = game.organism;
            // infected wall cells keep the viral load (and the fever) up
            if (Phase < 5) o.viralLoad = Mathf.Max(o.viralLoad, AliveInfected > 0 ? 0.58f : 0.30f);
            PeakTemp = Mathf.Max(PeakTemp, o.temperature);
            if (Specimen && Specimen.gameObject.activeSelf)
                Specimen.transform.Rotate(11f * Time.deltaTime, 18f * Time.deltaTime, 0f, Space.Self);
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
                if (startBeat >= 2) { SpecimenScanned = true; game.codex.Discover("virus"); }
                if (startBeat >= 4) { KeyProgress = 1f; game.codex.Discover("specificity"); game.antibodies.specific = true; }
                if (startBeat >= 7)
                {
                    game.codex.Discover("infected"); game.codex.Discover("tkiller");
                    game.codex.Discover("neutrophil"); game.codex.Discover("apoptosis");
                    o.viralLoad = 0f; Phase = 5;
                }
            }
            game.swimmer.regionMin = arenaS - 24f; game.swimmer.regionMax = arenaS + 22f;
            Imm.sMin = game.swimmer.regionMin + 1.5f; Imm.sMax = game.swimmer.regionMax - 1.5f;
            if (startBeat <= 1) yield return Scan();
            if (startBeat <= 3) yield return Key();
            if (startBeat <= 6) yield return Battle();
            if (startBeat <= 7) yield return Victory();
            yield return Debrief();
        }

        void SetupCells()
        {
            float[] ds = { -9f, -3f, 3f, 9f };
            float[] da = { -24f, 0f, 24f };
            for (int i = 0; i < cells.Count && i < ds.Length * da.Length; i++)
            {
                var cell = cells[i]; if (!cell) continue;
                bool violet = startBeat < 7 && (i == 2 || i == 9);
                bool infected = violet || (i == 0 && startBeat < 7);
                cell.Setup(game.vessel, Imm, game.fx, game.sound, arenaS + ds[i / 3] + (i % 2) * 0.8f,
                    focusAngle + da[i % 3] + ((i / 3) % 2) * 5f, infected, infected, violet, true);
                var sc = cell.GetComponent<Bvr2Scannable>(); if (sc) sc.scannable = false;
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
            Beat = 1; Phase = 1;
            var model = Imm.hedgehogTemplate.body;
            var sample = new GameObject("Фиолетовый вирус для сканирования", typeof(MeshFilter), typeof(MeshRenderer), typeof(SphereCollider));
            sample.transform.SetParent(transform, false);
            sample.transform.position = game.vessel.Centre(arenaS - 13f);
            sample.transform.localScale = Vector3.one * 0.78f;
            sample.GetComponent<MeshFilter>().sharedMesh = model.GetComponent<MeshFilter>().sharedMesh;
            var renderer = sample.GetComponent<MeshRenderer>(); renderer.sharedMaterial = model.sharedMaterial;
            sample.GetComponent<SphereCollider>().radius = 1.2f;
            Specimen = sample.AddComponent<Bvr2Scannable>();
            Specimen.codexId = "virus"; Specimen.displayName = "Фиолетовый вирус"; Specimen.highlight = renderer;
            Objective("Отсканируй фиолетовый вирус в просвете сосуда");
            yield return Say("Найди нарушителя и отсканируй.", Mood.Neutral);
            game.scanner.BeginInspection(44f, "virus");
            Prompt("Наведи сканер и удерживай левый курок", "Наведи прицел и удерживай ПКМ / F");
            while (game.scanner.NeedsScan("virus"))
            {
                Vector3 p = sample.transform.position;
                Hud.SetCompass(Vector3.Angle(game.rig.head.transform.forward, p - game.Head) > 18f ? p : (Vector3?)null, "фиолетовый вирус");
                if (autoplay) game.scanner.ForceScan("virus", p);
                yield return null;
            }
            SpecimenScanned = true;
            sample.SetActive(false);
            Hud.SetCompass(null, null); NoPrompt();
            game.scanner.BeginObjective(); game.scanner.locked = true;
            yield return WaitKnowledge();
        }

        IEnumerator Battle()
        {
            Phase = 3; Beat = 4;
            DeployAllies();
            Objective("Нейтрофилы соберут обезвреженные вирусы");
            game.Reveal("neutrophil", game.Head + game.rig.head.transform.forward * 2f);
            yield return WaitKnowledge();
            var focus = cells.Find(c => c && c.InfectedAlive);
            if (focus)
            {
                var head = game.rig.head.transform;
                for (int i = 0; i < killers.Count; i++)
                {
                    var ally = killers[i]; if (!ally) continue;
                    ally.transform.position = head.position - head.forward * 6f + head.right * i;
                    ally.Init(game.vessel, head, new Vector3(i % 2 == 0 ? -3.2f : 3.2f, -1f, 5.5f), game.fx);
                }
            }
            Objective("Сканер и BioTool переходят в режим стрельбы");
            yield return Say(ScannerBrief, Mood.Neutral);
            Objective("Фиолетовый вирус — три попадания. Фиолетовая клетка с Т-метками — пять");
            yield return Say(ArmourBrief, Mood.Serious);
            Objective("Успей уничтожить клетки с Т-метками, пока они не выпустили новые вирусы");
            yield return Say(WallFireBrief, Mood.Serious);
            int firstWave = Mathf.Clamp(startBeat - 3, 1, 3);
            Phase = 4;
            BeginCombat();
            for (int wave = firstWave; wave <= 3; wave++)
            {
                Beat = wave + 3;
                if (wave == 3)
                {
                    game.sound.Play("BVR2_Alarm", 0.45f);
                    yield return Say("Держись! Последняя волна — самая плотная.", Mood.Serious);
                }
                yield return FightWave(wave);
                if (wave < 3)
                {
                    Hud.Toast(wave == 1 ? "Первая волна отбита" : "Вторая волна отбита", Bvr2Style.Good, 1.4f);
                    if (focus)
                    {
                        Objective(wave == 1 ? "Как вирусы размножаются в клетках стенки" : "Как Т-киллеры распознают заражённую клетку");
                        game.Reveal(wave == 1 ? "infected" : "tkiller", focus.MarkedAimPoint);
                        yield return WaitKnowledge();
                    }
                    yield return Wait(1.5f);
                }
            }
            yield return FinishCombat();
            game.scanner.locked = game.bioTool.locked = false;
            Objective("Вирусов и заражённых клеток больше нет");
            game.Reveal("apoptosis", focus ? focus.MarkedAimPoint : game.Head);
            yield return WaitKnowledge();
        }

        const string ScannerBrief = "В левой руке — сканер. Новый режим — Сигнал. В правой — BioTool. Теперь он стреляет антителами.";
        const string ArmourBrief = "Ёжик! Держи курок.";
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
            game.blaster.SetCombatCells(cells); game.blaster.specific = true;
            game.blaster.autoplay = autoplay;
            game.blaster.SetActive(true);
            Hud.CommCompact = true;
        }

        void EndGuns()
        {
            game.blaster.SetActive(false);
            game.blaster.SetCombatCells(null); game.blaster.autoplay = false;
            Hud.SetCompass(null, null); NoPrompt();
        }

        // Mature sources supply the wave and can release up to ten reinforcements in the finale.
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
            float next = 0f, nextBud = 6f;
            while (issued < size || Imm.AliveViruses > 0 || (wave == 3 && AliveInfected > 0))
            {
                if (Bvr2Pause.Active) { yield return null; continue; }
                next -= Time.deltaTime;
                nextBud -= Time.deltaTime;
                if (wave == 3 && nextBud <= 0f && ExtraViruses < 10 && Imm.AliveViruses < maxLive)
                {
                    var bud = SpawnFromCell(ExtraViruses % 3 == 2);
                    if (bud)
                    {
                        if (!bud.armored) RouteToHealthyCell(bud);
                        ExtraViruses++; SpawnedViruses++; nextBud = 6f;
                    }
                }
                if (issued < size && (next <= 0f || expeditedSpawns > 0) && Imm.AliveViruses < maxLive)
                {
                    // Each group of five has three greens and two armoured purples.
                    bool violet = issued % 5 == 0 || issued % 5 == 3;
                    var virus = SpawnFromCell(violet);
                    if (!virus)
                    {
                        float angle = (issued * 137f) % 360f;
                        virus = Imm.Spawn(Imm.sMin, angle, 0.45f, 0.12f, 8f, violet);
                        if (virus) virus.EnterCombatFromUpstream(game.vessel.PointAt(Imm.sMin, game.vessel.Radius(Imm.sMin) * 0.45f, angle));
                    }
                    if (virus)
                    {
                        if (!violet && (issued % 10 == 1 || issued % 10 == 7)) RouteToHealthyCell(virus);
                        issued++; SpawnedViruses++;
                        if (expeditedSpawns > 0) expeditedSpawns--;
                        next = autoplay ? 0.45f : 1.43f - wave * 0.18f;
                    }
                }
                int remaining = size - issued + Imm.AliveViruses;
                Hud.SetObjective($"Волна {wave} / 3 · вирусов {remaining} · заражённых клеток {AliveInfected}");
                var virusTarget = Imm.NearestVirus(game.Head, 90f, false, false);
                var wall = virusTarget ? null : cells.Find(c => c && c.CanShootInCombat);
                Vector3? aim = virusTarget ? virusTarget.transform.position : wall ? wall.MarkedAimPoint : (Vector3?)null;
                bool outside = aim.HasValue && Vector3.Angle(game.rig.head.transform.forward, aim.Value - game.Head) > 25f;
                Hud.SetCompass(outside ? aim : null, wall ? "клетка с Т-метками" : virusTarget && virusTarget.armored ? "фиолетовый вирус" : "вирус");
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
                KeyProgress = (float)key.Locks / key.needed;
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
            KeyProgress = 1f;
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

        // ---------------- victory ---------------------------------------------------------------
        IEnumerator Victory()
        {
            Beat = 7; Phase = 5;
            var o = game.organism;
            Bvr2Time.SlowMo(0.25f, autoplay ? 0.3f : 2.2f);
            Imm.replicate = false;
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
        public void DebugLookAtFocus() { if (Specimen && Specimen.gameObject.activeSelf) game.rig.LookAt(Specimen.transform.position); else { var c = cells.Find(x => x && x.InfectedAlive); if (c) game.rig.LookAt(c.MarkedAimPoint); } }
        public void DebugLookAtNearest() { var v = Imm.NearestVirus(game.Head, 80f, false); if (v) game.rig.LookAt(v.transform.position); }
        public void DebugLookAtKey() { game.rig.LookAt(game.Head + game.rig.head.transform.forward); }
        public void DebugKeyAlign() { if (key) key.AutoAlign(); }
        public void DebugAutoplay(int on) { if (game.blaster) game.blaster.autoplay = on != 0; }
        public void DebugSpawn(int n) { expeditedSpawns = Mathf.Clamp(n, 0, 50); }
        public void DebugSignalCell(int i) { if (i >= 0 && i < cells.Count && cells[i]) Imm.Signal(cells[i].transform.position + cells[i].transform.up * 1.4f, false); }
        public void DebugFlags(bool on) { foreach (var c in cells) if (c) c.flagsShown = on; }
    }
}
