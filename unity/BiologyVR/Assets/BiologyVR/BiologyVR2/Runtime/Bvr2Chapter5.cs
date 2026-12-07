using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>
    /// Chapter 5 «Очаг» — the final battle (scene 15 of the script). The artery widens at a fork; a patch of the
    /// wall is infected: swollen cells bud new virions, fever is high. Phases: hold the line synchronised with a
    /// neutrophil (swing through virions, as in chapter 3) while the scanner works on the key; armoured "hedgehogs"
    /// shrug ordinary antibodies off → the key puzzle (fit the antibody's paratope to the epitope, slow motion)
    /// gives specific antibodies → traitors: infected cells show flags, mark them with the Signal and the
    /// T-killers make them die by apoptosis (a healthy cell marked by mistake gets damaged) → the last surge:
    /// Synchronisation as a T-killer, destroying freshly infected cells while antibodies in the blood clear the
    /// virions → victory, fever falls, immune memory → debrief.
    /// </summary>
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
        public int SpotsKilledBySync { get; private set; }
        public int GreenWallHits { get; private set; }
        public int VioletWallCuts { get; private set; }
        Bvr2SurgeBlade blade;
        public int Phase { get; private set; }
        public override string StatusLine => base.StatusLine + $" · key {KeyProgress:F2} · alive {(Imm ? Imm.AliveViruses : 0)} · spots {(Imm ? Imm.SpotCount : 0)} · infectedCells {AliveInfected} · load {game.organism.viralLoad:F2} · t {game.organism.temperature:F1} · peak {PeakTemp:F1} · healthyHit {HealthyHit} · keyMistakes {(key ? key.Mistakes : 0)} · syncKills {SpotsKilledBySync} · greenShots {GreenWallHits} · violetCuts {VioletWallCuts} · {(game.blaster ? game.blaster.StatusLine : "")}";

        Bvr2Immune Imm => game.immune;
        Transform board; bool hooked, glanced; float keyBonus, ambientBefore = -1;
        int AliveInfected { get { int n = 0; foreach (var c in cells) if (c && c.InfectedAlive) n++; return n; } }

        void Start() { HideProps(); }

        void HideProps()
        {
            foreach (var c in cells) if (c) c.gameObject.SetActive(false);
            foreach (var k in killers) if (k) k.gameObject.SetActive(false);
            if (key) key.Hide();
        }

        protected override void ResetProps()
        {
            blade?.End();
            Imm.OnKilled -= SurgeKill;
            ResetShared();
            HideProps();
            if (board) Destroy(board.gameObject);
            if (game.abilities) { game.abilities.signalUnlocked = false; game.abilities.SetMode(Bvr2Abilities.Mode.Attract, false); }
            game.bioTool.locked = false; game.swimmer.frozen = false;
            if (game.blaster) { game.blaster.OnGlance -= Glanced; game.blaster.OnHit -= Hit; game.blaster.SetActive(false); game.blaster.specific = false; }
            game.scanner.locked = false;
            if (game.blaster) game.blaster.autoplay = false;
            RestoreBlood();
            if (ambientBefore > 0) { game.environment.ambientStrength = ambientBefore; ambientBefore = -1; }
            for (int i = 0; i < Imm.phagocytes.Count; i++) if (Imm.phagocytes[i]) { Imm.phagocytes[i].tint = new Color(0, 0, 0, 0); Imm.phagocytes[i].transform.localScale = Vector3.one; }
            KeyProgress = 0; PeakTemp = 36.6f; HealthyHit = 0; SpotsKilledBySync = GreenWallHits = VioletWallCuts = 0; Phase = 0; keyBonus = 0; glanced = false;
        }

        void Hook()
        {
            if (hooked) return; hooked = true;
            Imm.OnSignal += (p, beat) => { if (Running && Phase == 3) Dispatch(p); };
            Imm.OnGlance += v =>
            {
                if (!Running || Phase != 1) return;
                keyBonus += 0.02f;
                if (!glanced) { glanced = true; Prof.Say("Ёжик! По броне обычные антитела соскальзывают. Но держи на нём сканер — так ключ найдётся быстрее.", Mood.Serious); }
            };
            foreach (var c in cells)
            {
                if (!c) continue;
                c.OnApoptosis += cell => { if (Running && !game.codex.Has("apoptosis")) game.Reveal("apoptosis", cell.transform.position + cell.transform.up * 1.5f); };
                c.OnDamaged += cell => { if (!Running) return; HealthyHit++; Prof.Say("Это была здоровая клетка — на ней не было флажков! Т-киллер повредил стенку.", Mood.Serious); };
            }
        }

        void Update()
        {
            if (!Running) return;
            var o = game.organism;
            // infected wall cells keep the viral load (and the fever) up
            if (Phase < 5) o.viralLoad = Mathf.Max(o.viralLoad, 0.08f * AliveInfected);
            PeakTemp = Mathf.Max(PeakTemp, o.temperature);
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
            var o = game.organism; o.ResetState();
            Hud.showTemperature = true;
            game.scanner.locked = false;
            game.abilities.impulseUnlocked = true;
            Imm.replicate = true; Imm.maxAlive = 44;
            SetupCells();
            // the fork: the mouth of a side branch opens in the wall opposite the focus
            var env = game.environment;
            env.windowOn = true; env.windowS = arenaS + 16f; env.windowAngle01 = Mathf.Repeat(focusAngle + 180f, 360f) / 360f;
            env.windowHalfLength = 5f; env.windowHalfAngle01 = 0.085f; env.windowRagged = 0f; env.windowSlit = true; env.windowEdge = new Color(0.95f, 0.5f, 0.5f, 1f);
            o.viralLoad = 0.55f; o.temperature = 38.1f;
            game.sound.Mood("tension");
            if (startBeat <= 0) yield return Intro();
            else
            {
                Arrive(startBeat <= 1 ? arenaS - 22f : arenaS - 6f); Prof.Appear(true);
                if (startBeat >= 2) game.codex.Discover("infected");
                if (startBeat >= 2) DeployAllies();
                if (startBeat >= 3) { game.codex.Discover("neutrophil"); game.antibodies.unlocked = true; game.abilities.signalUnlocked = true; game.abilities.SetMode(Bvr2Abilities.Mode.Signal, false); }
                if (startBeat >= 4) { game.codex.Discover("specificity"); game.antibodies.specific = true; }
                if (startBeat >= 5) game.codex.Discover("tkiller");
                if (startBeat >= 6) { game.codex.Discover("apoptosis"); foreach (var c in cells) if (c && c.InfectedAlive) c.Hit(); o.viralLoad = 0.35f; }
                if (startBeat >= 8) { o.viralLoad = 0f; Phase = 6; }
            }
            if (startBeat <= 1) yield return Scan();
            if (startBeat <= 2) yield return Hold();
            if (startBeat <= 3) yield return Key();
            if (startBeat <= 5) yield return Traitors();
            if (startBeat <= 6) yield return Surge();
            if (startBeat <= 7) yield return Victory();
            yield return Debrief();
        }

        void SetupCells()
        {
            // a 4 × 3 patch of wall cells; infected ones scattered among healthy ones
            bool[] pattern = { true, false, true, false, true, true, true, true, false, false, true, false };
            float[] ds = { -9f, -3f, 3f, 9f }; float[] da = { -24f, 0f, 24f };
            for (int i = 0; i < cells.Count && i < pattern.Length; i++)
            {
                var c = cells[i]; if (!c) continue;
                c.Setup(game.vessel, Imm, game.fx, game.sound, arenaS + ds[i / 3] + (i % 2) * 0.8f, focusAngle + da[i % 3] + ((i / 3) % 2) * 5f, pattern[i]);
                var sc = c.GetComponent<Bvr2Scannable>(); if (sc) sc.scannable = pattern[i];
            }
        }

        void DeployAllies()
        {
            var head = game.rig.head.transform;
            Imm.Deploy(4, head);
            // two of the four phagocytes are neutrophils: smaller, lilac
            for (int i = 2; i < Imm.phagocytes.Count; i++) if (Imm.phagocytes[i]) { Imm.phagocytes[i].tint = new Color(0.86f, 0.82f, 1f, 1f); Imm.phagocytes[i].transform.localScale = Vector3.one * 0.72f; }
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
                t += Time.unscaledDeltaTime;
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
            Bvr2WallCell target = null; foreach (var c in cells) if (c && c.infected) { target = c; break; }
            game.scanner.BeginObjective("infected");
            while (game.scanner.NeedsScan("infected"))
            {
                if (target) Hud.SetCompass(Vector3.Angle(game.rig.head.transform.forward, target.transform.position - game.Head) > 30f ? target.transform.position : (Vector3?)null, "клетка");
                if (autoplay && target) game.scanner.ForceScan("infected", target.transform.position);
                yield return null;
            }
            Hud.SetCompass(null, null); NoPrompt();
            yield return WaitKnowledge();
        }

        // ---------------- phase 1: hold ------------------------------------------------------
        /// <summary>
        /// «Тир антител» (reworked 09.11 after playtest: chasing virions while swimming was awkward). The player holds the
        /// centre of the arena, standing still and facing the infected wall; the BioTool fires antibody bolts
        /// (<see cref="Bvr2Blaster"/>). Ordinary virions are neutralised by a hit; armoured hedgehogs make the bolts
        /// ricochet — and every ricochet helps the scanner read their spikes, so the key is found sooner.
        /// </summary>
        IEnumerator Hold()
        {
            Beat = 2; Phase = 1;
            var sw = game.swimmer; sw.regionMin = arenaS - 24f; sw.regionMax = arenaS + 22f;
            Imm.sMin = sw.regionMin + 1.5f; Imm.sMax = sw.regionMax - 1.5f; // virions stay in the arena
            if (Imm.phagocytes.Count > 0 && !Imm.phagocytes[0].gameObject.activeSelf) DeployAllies();
            game.Reveal("neutrophil", game.Head + game.rig.head.transform.forward * 2.2f);
            yield return WaitKnowledge();
            StandInArena();
            var bl = game.blaster;
            bl.specific = false; bl.autoplay = autoplay; bl.SetActive(true); Hud.CommCompact = true;
            // a clear line of fire: fewer blood cells, none between the player and the infected wall
            if (shooterDensity < 0) shooterDensity = game.blood.density;
            game.blood.density = shooterDensity * 0.5f;
            { var v = game.vessel; game.blood.SetFocus(v.PointAt(arenaS, v.Radius(arenaS), focusAngle), 1.8f, 30f); }
            game.bioTool.locked = true; game.abilities.SetMode(Bvr2Abilities.Mode.Attract, false);
            yield return Say("Нейтрофилы держат фланги, центр — твой. Я перенастроил BioTool: теперь он стреляет антителами. Целься и жми курок!", Mood.Surprised);
            Hud.Title("ТИР АНТИТЕЛ", "держи центр", 2.2f);
            hitsForBark = 0;
            bl.OnGlance += Glanced; bl.OnHit += Hit;
            Objective("Держи центр, пока сканер ищет ключ");
            foreach (var c in cells) if (c) { c.releasing = true; c.releaseEvery = 18f; }
            Prompt("Правый курок — выстрел антителами · ёжиков тоже бей: рикошеты ускоряют ключ", "ЛКМ — выстрел антителами (наведи прицел на вирус)");
            float t = 0, spawnT = 0; int spawned = 0;
            float duration = autoplay ? 6f : 55f;
            while (KeyProgress < 1f)
            {
                float dt = Time.unscaledDeltaTime; t += dt; spawnT += dt;
                KeyProgress = Mathf.Clamp01(t / duration + keyBonus);
                if (spawnT > 2.1f && Imm.AliveViruses < 16)
                {
                    spawnT = 0; spawned++;
                    if (spawned % 6 == 0) Swarm();
                    else SpawnLane(spawned % 3, spawned % 4 == 0);
                }
                Hud.SetObjective($"Держи центр!  Ключ {Mathf.RoundToInt(KeyProgress * 100)} %  ·  вирусов {Imm.AliveViruses}  ·  попаданий {bl.Hits}  ·  {game.organism.temperature:0.0}°");
                var near = Imm.NearestVirus(game.Head, 40f, false, false);
                Hud.SetCompass(near && Vector3.Angle(game.rig.head.transform.forward, near.transform.position - game.Head) > 45f ? near.transform.position : (Vector3?)null, "вирус");
                yield return null;
            }
            bl.OnGlance -= Glanced; bl.OnHit -= Hit;
            bl.SetActive(false); Hud.CommCompact = false; RestoreBlood(); game.bioTool.locked = false; game.swimmer.frozen = false;
            Hud.SetCompass(null, null); NoPrompt();
            game.sound.Play("SFX_Reveal", 0.9f);
        }

        int hitsForBark;
        void Glanced(Bvr2Virus v)
        {
            keyBonus += 0.025f;
            if (!glanced) { glanced = true; Prof.Say("Ёжик! От брони обычные антитела отскакивают. Но каждый рикошет помогает сканеру прочитать его шипы — ключ найдётся быстрее!", Mood.Serious); }
            else Prof.React(Reaction.Worry);
        }
        void Hit(Bvr2Virus v)
        {
            if (++hitsForBark % 9 == 0) Prof.Bark(Pick("Точно в цель!", "Хороший выстрел!", "Вот это меткость!", "Ещё один готов!"), Reaction.Cheer);
        }

        float shooterDensity = -1f;
        void RestoreBlood()
        {
            game.blood.ClearFocus();
            if (shooterDensity >= 0) { game.blood.density = shooterDensity; shooterDensity = -1f; }
        }

        /// <summary>The player stands at the centre of the arena, facing the infected wall, held still.</summary>
        void StandInArena()
        {
            var v = game.vessel;
            Vector3 c = v.Centre(arenaS), focus = v.PointAt(arenaS, v.Radius(arenaS), focusAngle);
            game.swimmer.Teleport(c, (focus - c).normalized);
            game.swimmer.frozen = true;
        }

        /// <summary>Lanes: 0 — with the stream from upstream, 1 — from the top of the arena, 2 — the infected wall itself.</summary>
        void SpawnLane(int lane, bool hedgehog)
        {
            float up = game.vessel.AngleOf(arenaS, Vector3.up);
            switch (lane)
            {
                case 0: Imm.Spawn(arenaS - 22f + Random.Range(-3f, 3f), Random.Range(0f, 360f), Random.Range(0.1f, 0.4f), hedgehog ? 0.5f : 0.8f, 7f, hedgehog); break;
                case 1: Imm.Spawn(arenaS + Random.Range(-8f, 8f), up + Random.Range(-30f, 30f), 0.55f, hedgehog ? 0.45f : 0.85f, 7f, hedgehog); break;
                default:
                    var c = cells[Random.Range(0, cells.Count)];
                    Imm.Spawn(c.s, c.angleDeg + Random.Range(-10f, 10f), 0.45f, hedgehog ? 0.45f : 0.8f, 7f, hedgehog); break;
            }
        }

        void Swarm()
        {
            float s0 = arenaS - 18f, a0 = Random.Range(0f, 360f);
            for (int i = 0; i < 5; i++) Imm.Spawn(s0 + Random.Range(-1.2f, 1.2f), a0 + Random.Range(-12f, 12f), 0.3f + Random.Range(-0.08f, 0.08f), 0.85f, 6.5f);
        }

        // ---------------- phase 2: the key -------------------------------------------------
        IEnumerator Key()
        {
            Beat = 3; Phase = 2;
            var head = game.rig.head.transform;
            Vector3 f = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized; if (f.sqrMagnitude < 0.01f) f = head.forward;
            game.swimmer.frozen = true;
            Bvr2Time.SlowMo(0.08f, 900f);
            Bvr2Environment.Current?.SetFocus(true);
            key.Show(game.rig.transform, head.position + f * 0.85f - Vector3.up * 0.05f, Quaternion.LookRotation(f, Vector3.up));
            game.blood.SetFocus(head.position + f * 0.85f, 0.8f);
            Hud.TopHidden = false;
            Objective("Подбери ключ: эпитоп к антителу");
            Prompt("Стик — вращать вирион · курок — пристыковать", "WASD — вращать вирион · ЛКМ — пристыковать");
            yield return Say("Сканер поймал ёжика! Поверни вирион так, чтобы шип с таким же кончиком, как у антитела, смотрел на антитело, — и пристыкуй.", Mood.Neutral);
            float autoT = 0; int autoStep = 0;
            while (!key.Done)
            {
                Hud.SetObjective($"Подбери ключ: совпадений {key.Locks}/{key.needed}");
                if (autoplay)
                {
                    autoT += Time.unscaledDeltaTime;
                    if (autoT > 0.3f)
                    {
                        autoT = 0;
                        if (autoStep == 0) { key.AutoAlignWrong(); key.TryDock(); } // check the bounce once
                        else { key.AutoAlign(); key.TryDock(); }
                        autoStep++;
                    }
                }
                if (key.Mistakes == 1 && !autoplay && !Prof.Busy && Time.frameCount % 600 == 0) Prof.Say("Этот кончик не подходит. Ищи шип с колечком — как на концах антитела.", Mood.Neutral);
                yield return null;
            }
            Hud.SetObjective($"Подбери ключ: совпадений {key.Locks}/{key.needed}");
            game.sound.Play("SFX_Success_Step", 1f);
            for (float w = 0; w < (autoplay ? 0.1f : 0.8f); w += Time.unscaledDeltaTime) yield return null;
            key.Hide(); NoPrompt();
            Bvr2Time.Release(); game.swimmer.frozen = false;
            Bvr2Environment.Current?.SetFocus(false); game.blood.ClearFocus();
            game.antibodies.specific = true;
            Hud.Toast("+ СПЕЦИФИЧЕСКИЕ АНТИТЕЛА", Bvr2Style.Knowledge, 2.8f);
            game.Reveal("specificity", game.Head + game.rig.head.transform.forward * 2f);
            yield return WaitKnowledge();
            yield return Say("Теперь одно попадание антителами — и вирион нейтрализован. Даже ёжик!", Mood.Smile);
            // predict before the traitors
            if (autoplay) game.question.ForcedChoice = 0;
            yield return game.question.Ask("Как остановить вирус, который уже размножается внутри клетки?", new[] { "уничтожить заражённую клетку", "пометить её антителами", "поднять температуру ещё выше" }, 0);
            bool right = game.question.LastChoice == 0; if (right) CorrectPredictions++;
            yield return Say(right ? "Правильно! Антитела внутрь клетки не пролезают — тут нужны Т-киллеры." : "Антитела внутрь клетки не достают. Заражённую клетку надо уничтожить — это работа Т-киллеров.", right ? Mood.Smile : Mood.Neutral);
        }

        // ---------------- phase 3: traitors --------------------------------------------------
        IEnumerator Traitors()
        {
            Beat = 5; Phase = 3;
            var head = game.rig.head.transform;
            Vector3[] slots = { new(-3.2f, -1.2f, 5.5f), new(3.2f, -1f, 6f) };
            for (int i = 0; i < killers.Count; i++) if (killers[i]) { killers[i].transform.position = head.position - head.forward * 6f + Random.insideUnitSphere; killers[i].Init(game.vessel, head, slots[i % slots.Length], game.fx); }
            foreach (var c in cells) if (c) { c.flagsShown = true; c.releaseEvery = 10f; }
            Imm.autoEatDebris = true; Imm.debrisFade = 14f;
            game.sound.Play("SFX_Reveal", 0.9f);
            game.Reveal("tkiller", game.Head + game.rig.head.transform.forward * 2.2f);
            yield return WaitKnowledge();
            game.abilities.SetMode(Bvr2Abilities.Mode.Signal, false);
            yield return Say("Заражённые клетки выставили флажки. Отмечай их Сигналом — Т-киллеры пойдут в атаку. Здоровые не трогай!", Mood.Serious);
            Prof.Say("Вирусы в крови теперь берут на себя антитела. Твоя задача — найти клетки с флажками.", Mood.Neutral);
            Objective("Отметь заражённые клетки Сигналом");
            Prompt("Правый курок на клетку с флажками — Сигнал", "ЛКМ на клетку с флажками — Сигнал");
            float t = 0, spawnT = 0, autoT = 0, neutralT = 0; bool autoMistake = false;
            while (AliveInfected > 0) // cells infected during the fight (spots) are left for the last surge
            {
                float dt = Time.unscaledDeltaTime; t += dt; spawnT += dt;
                if (spawnT > 7f && Imm.AliveViruses < 8) { spawnT = 0; SpawnLane(Random.Range(0, 2), Random.value < 0.3f); }
                // plasma cells already make the specific antibodies: virions in the blood are neutralised one by one
                neutralT += dt;
                if (neutralT > 0.7f) { neutralT = 0; foreach (var v in Imm.viruses) if (v.gameObject.activeSelf && v.Alive && !v.Tagged && !v.debris && v.Current == Bvr2Virus.State.Free && Vector3.Distance(v.transform.position, game.Head) < 35f) { v.Neutralize(); break; } }
                Hud.SetObjective($"Заражённых клеток {AliveInfected + Imm.SpotCount}  ·  вирусов {Imm.AliveViruses}  ·  {game.organism.temperature:0.0}°");
                Bvr2WallCell next = null; foreach (var c in cells) if (c && c.InfectedAlive && !c.Targeted) { next = c; break; }
                if (next && !autoplay) Hud.SetCompass(Vector3.Angle(game.rig.head.transform.forward, next.transform.position - game.Head) > 35f ? next.transform.position : (Vector3?)null, "флажки");
                if (autoplay || t > 100f)
                {
                    autoT += dt;
                    if (autoT > 0.7f)
                    {
                        autoT = 0;
                        if (autoplay && !autoMistake) { autoMistake = true; foreach (var c in cells) if (c && !c.infected && c.Current == Bvr2WallCell.State.Alive) { Imm.Signal(c.transform.position + c.transform.up * 1.4f, false); break; } }
                        else if (next) Imm.Signal(next.transform.position + next.transform.up * 1.4f, false);
                        else { var sp = Imm.NearestSpot(game.Head, 80f); if (sp.HasValue) Imm.Signal(sp.Value, false); }
                        // a decent player sprays specific antibodies at whatever comes close
                        foreach (var v in Imm.viruses) if (v.gameObject.activeSelf && v.Alive && !v.Tagged && !v.debris && Vector3.Distance(v.transform.position, game.Head) < 30f) v.Neutralize();
                    }
                }
                yield return null;
            }
            Hud.SetCompass(null, null); NoPrompt();
            game.sound.Play("SFX_Success_Step", 0.9f);
            yield return Say("Очаг почти погас! Но он готовит последний выброс…", Mood.Surprised);
        }

        /// <summary>The player's Signal near a wall cell (or an infected spot) sends a free T-killer there.</summary>
        float lastBusyToast = -100f;
        void Dispatch(Vector3 p)
        {
            Bvr2TKiller free = null; foreach (var k in killers) if (k && k.gameObject.activeSelf && k.Free) { free = k; break; }
            if (!free) { if (!autoplay && Time.unscaledTime - lastBusyToast > 6f) { lastBusyToast = Time.unscaledTime; Hud.Toast("Т-киллеры заняты — подожди", Bvr2Style.TextDim, 1.4f); } return; }
            Bvr2WallCell best = null; float bd = 4.2f * 4.2f;
            foreach (var c in cells)
            {
                if (!c || c.Current != Bvr2WallCell.State.Alive || c.Targeted) continue;
                float d = (c.transform.position - p).sqrMagnitude; if (d < bd) { bd = d; best = c; }
            }
            // an infected spot (a cell infected during the fight) closer than any wall cell wins
            var spot = Imm.NearestSpot(p, 4f);
            if (spot.HasValue && (!best || (spot.Value - p).sqrMagnitude < bd)) { Vector3 at = spot.Value; free.SendTo(at, () => Imm.KillSpotNear(at, 1.5f)); return; }
            if (best) free.Send(best);
        }

        // ---------------- phase 4: the last surge, synchronised as a T-killer ----------------
        IEnumerator Surge()
        {
            Beat = 6; Phase = 4;
            game.sound.Play("BVR2_Alarm", 0.8f);
            for (int i = 0; i < 16; i++) SpawnLane(i % 3, i % 4 == 3);
            yield return Say("Последняя волна! Подключаю тебя к Т-киллеру: уничтожай клетки, которые успеют заразиться. Вирусы в крови берут на себя антитела.", Mood.Surprised);
            game.sync.tKiller = true;
            game.sync.Begin(0);
            Step = "синхронизация";
            Hud.Title("СИНХРОНИЗАЦИЯ", "ты — Т-киллер", 2.5f);
            Prompt("Зелёные — стреляй правым курком · фиолетовые — разрезай взмахом левой",
                "Зелёные — прицелься и нажми ЛКМ · фиолетовые вблизи — взмах ПКМ");
            game.antibodies.unlocked = false;
            game.scanner.locked = game.bioTool.locked = true;
            game.abilities.SetMode(Bvr2Abilities.Mode.Attract, false);
            var blaster = game.blaster;
            blaster.specific = false; blaster.autoplay = autoplay; blaster.SetActive(true);
            if (blade == null) blade = new Bvr2SurgeBlade(game, transform);
            blade.Begin();
            Imm.OnKilled += SurgeKill;
            float timeLeft = autoplay ? 6f : 30f, nextPair = 0f, neutral = 0f;
            int lane = 0;
            while (timeLeft > 0f || GreenWallHits == 0 || VioletWallCuts == 0)
            {
                if (Bvr2Pause.Active) { blade.Pause(); yield return null; continue; }
                float dt = Time.deltaTime;
                timeLeft = Mathf.Max(0f, timeLeft - dt);
                nextPair -= dt;
                if (nextPair <= 0f)
                {
                    float s = arenaS + (lane % 3 - 1) * 4f;
                    Imm.ExposeWallTarget(s, focusAngle + 10f, false);
                    Imm.ExposeWallTarget(s + 1.8f, focusAngle - 10f, true);
                    if (lane > 0 && timeLeft > 0f && Imm.AliveViruses < 16)
                        for (int i = 0; i < 3; i++) SpawnLane((lane + i) % 3, i == 2);
                    nextPair = 3.2f; lane++;
                }
                blade.Tick(autoplay);
                // The original plasma antibodies still clear free virions while the player treats the wall.
                neutral += dt;
                if (neutral >= 0.45f)
                {
                    neutral = 0f;
                    foreach (var v in Imm.viruses)
                        if (v.gameObject.activeSelf && v.Alive && !v.WallFocus && !v.Tagged && !v.debris && v.Current == Bvr2Virus.State.Free)
                        { v.Neutralize(); break; }
                }
                Vector3? guide = null;
                float nearest = float.MaxValue;
                foreach (var v in Imm.viruses)
                {
                    if (!v.gameObject.activeSelf || !v.Alive || !v.WallFocus) continue;
                    if (timeLeft <= 0f && (v.armored ? VioletWallCuts : GreenWallHits) > 0) continue;
                    float distance = (v.transform.position - game.Head).sqrMagnitude;
                    if (distance < nearest) { nearest = distance; guide = v.transform.position; }
                }
                Hud.SetCompass(guide, "очаг");
                string remaining = timeLeft > 0f ? $"{Mathf.CeilToInt(timeLeft)} с" : GreenWallHits == 0 ? "выстрели в зелёный очаг" : "разрежь фиолетовый очаг";
                Hud.SetObjective($"Последняя волна · {remaining}   Зелёных очагов сбито {GreenWallHits}   Фиолетовых разрезано {VioletWallCuts}");
                yield return null;
            }
            Imm.OnKilled -= SurgeKill;
            blade.End(); blaster.SetActive(false); blaster.autoplay = false;
            game.sync.End(); game.sync.tKiller = false;
            game.scanner.locked = game.bioTool.locked = false;
            game.antibodies.unlocked = true;
            game.abilities.SetMode(Bvr2Abilities.Mode.Signal, false);
            Hud.SetCompass(null, null); NoPrompt();
        }

        void SurgeKill(Bvr2Virus virus, bool byPlayer)
        {
            if (!byPlayer || !virus.WallFocus) return;
            if (virus.armored) VioletWallCuts++; else GreenWallHits++;
            SpotsKilledBySync++;
            if (SpotsKilledBySync % 4 == 1) Prof.Bark(Pick("Попал!", "Минус одна заражённая!", "Так держать!"), Reaction.Cheer);
        }

        // ---------------- victory ---------------------------------------------------------------
        IEnumerator Victory()
        {
            Beat = 7; Phase = 5;
            var o = game.organism;
            // the last virions are neutralised in slow motion; allies finish the remaining infected cells
            Bvr2Time.SlowMo(0.25f, autoplay ? 0.3f : 2.2f);
            Imm.replicate = false;
            foreach (var v in Imm.viruses) if (v.gameObject.activeSelf && v.Alive && !v.debris) { if (v.Current == Bvr2Virus.State.Free) v.Neutralize(); else v.Kill(false); }
            int guard = 0; while (Imm.SpotCount > 0 && guard++ < 50) { var sp = Imm.NearestSpot(game.Head, 200f); if (!sp.HasValue || !Imm.KillSpotNear(sp.Value, 0.5f)) break; }
            foreach (var c in cells) if (c && c.InfectedAlive) c.Hit();
            game.sound.Play("BVR2_Victory", 1f);
            game.sound.Mood("recovery");
            Hud.Title("ОЧАГ ПОГАШЕН", "вирусная нагрузка падает", 3f);
            if (ambientBefore < 0) ambientBefore = game.environment.ambientStrength;
            Objective("Стенка восстанавливается");
            float t = 0; float load0 = o.viralLoad;
            while (t < (autoplay ? 0.5f : 4f))
            {
                t += Time.unscaledDeltaTime; float k = Mathf.Clamp01(t / (autoplay ? 0.5f : 4f));
                o.viralLoad = Mathf.Lerp(load0, 0f, k);
                game.environment.ambientStrength = Mathf.Lerp(ambientBefore, ambientBefore * 1.45f, Mathf.Sin(k * Mathf.PI * 0.5f)); // the wall brightens
                yield return null;
            }
            o.viralLoad = 0;
            Imm.ClearSpots();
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
        public void DebugSpawn(int n) { for (int i = 0; i < n; i++) SpawnLane(i % 3, i % 3 == 1); }
        public void DebugSignalCell(int i) { if (i >= 0 && i < cells.Count && cells[i]) Imm.Signal(cells[i].transform.position + cells[i].transform.up * 1.4f, false); }
        public void DebugFlags(bool on) { foreach (var c in cells) if (c) c.flagsShown = on; }
    }
}
