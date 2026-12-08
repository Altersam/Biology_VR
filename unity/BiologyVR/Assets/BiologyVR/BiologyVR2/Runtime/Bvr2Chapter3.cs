using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>
    /// Chapter 3 «Первый контакт» (scenes 08–09 of the script): a virus in the blood → scan it → open the
    /// capsid with both hands in slow motion → scan the spike (antigen) → predict → antibodies (left hand)
    /// tag viruses → macrophages arrive, the Signal (right hand) sends them to the tagged ones →
    /// climax «Линия обороны» (09.11): synchronised with a macrophage, the player stands facing upstream and cuts
    /// the virions the blood brings at them on the heartbeat, Beat Saber style (<see cref="Bvr2Rhythm"/>; gold =
    /// antibody-tagged, either hand); misses infect the wall and raise the fever → results → debrief.
    /// </summary>
    public sealed class Bvr2Chapter3 : Bvr2ChapterBase
    {
        public override int Number => 3;
        public override string Title => "Первый контакт";

        public float startS = 1372f, arenaS = 1452f;
        public Transform virusExhibit, halfA, halfB, rna;
        public Bvr2Scannable antigenSpike;

        public float PeakLoad { get; private set; }
        public int Wave { get; private set; }
        public int SyncEaten { get; private set; }
        public int BestCombo { get; private set; }
        public float Accuracy { get; private set; }
        public override string StatusLine => base.StatusLine + $" · wave {Wave} · alive {(game.immune ? game.immune.Alive : 0)} · killed {(game.immune ? game.immune.Killed : 0)} · eaten {(game.sync ? game.sync.Eaten : 0)} · combo {BestCombo} · {(game.rhythm ? game.rhythm.StatusLine : "")} · load {game.organism.viralLoad:F2} · t {game.organism.temperature:F1}";

        Bvr2Immune Imm => game.immune;
        Transform board; Vector3 halfARest, halfBRest; bool restSaved, feverObserved;

        void Start() { HideProps(); }

        void HideProps() { if (virusExhibit) virusExhibit.gameObject.SetActive(false); }

        protected override void ResetProps()
        {
            ResetShared();
            HideProps();
            if (board) Destroy(board.gameObject);
            if (game.abilities) { game.abilities.signalUnlocked = false; game.abilities.SetMode(Bvr2Abilities.Mode.Attract, false); }
            game.bioTool.locked = false;
            PeakLoad = 0; Wave = 0; SyncEaten = 0; BestCombo = 0; Accuracy = 0; feverObserved = false; missStreak = 0; lastAdvice = lastCheerBark = lastMissBark = -100f;
            if (game.sync && game.sync.Active) game.sync.End();
            if (game.rhythm && game.rhythm.Active) { game.rhythm.OnComboMilestone -= ComboCheer; game.rhythm.OnMiss -= MissWince; game.rhythm.OnCellHit -= CellWorry; game.rhythm.End(); }
            RestoreStage();
            game.swimmer.frozen = false;
        }

        void Update()
        {
            if (!Running) return;
            PeakLoad = Mathf.Max(PeakLoad, game.organism.viralLoad);
            if (game.rhythm && game.rhythm.Active && game.organism.temperature >= 37.6f) feverObserved = true;
            if (Time.frameCount % 15 == 0) Hud.SetCounters($"ЗНАНИЯ {game.codex.FoundIn(3)}/{game.codex.CountIn(3)}", $"УНИЧТОЖЕНО {Imm.Killed + (game.rhythm ? game.rhythm.Cuts : 0)}");
        }

        protected override IEnumerator Run()
        {
            ResetProps();
            var o = game.organism; o.ResetState();
            Hud.showTemperature = true;
            game.scanner.locked = false;
            game.abilities.impulseUnlocked = true;
            Imm.replicate = false;
            game.sound.Mood("calm");
            if (startBeat <= 0) yield return Intro();
            else
            {
                float[] at = { startS, startS + 20f, startS + 30f, startS + 40f, startS + 50f, arenaS - 4f, arenaS, arenaS };
                Arrive(at[Mathf.Clamp(startBeat, 0, at.Length - 1)]); Prof.Appear(true); o.viralLoad = 0.12f;
                if (startBeat >= 2) game.codex.Discover("virus");
                if (startBeat >= 3) game.codex.Discover("antigen");
                if (startBeat >= 4) { game.codex.Discover("antibody"); game.antibodies.unlocked = true; }
                if (startBeat >= 5) { game.codex.Discover("phagocytosis"); game.abilities.signalUnlocked = true; game.abilities.SetMode(Bvr2Abilities.Mode.Signal, false); }
            }
            if (startBeat <= 1) yield return Discover();
            if (startBeat <= 2) yield return OpenVirus();
            if (startBeat <= 3) yield return Antibodies();
            if (startBeat <= 4) yield return SignalBeat();
            if (startBeat <= 5) yield return Waves();
            if (startBeat <= 6) yield return Synchronise();
            yield return Debrief();
        }

        IEnumerator Intro()
        {
            Beat = 0;
            Arrive(startS, 1.2f);
            game.sound.Play("SFX_Transition", 0.9f);
            Hud.Title("ГЛАВА 3 · ПЕРВЫЙ КОНТАКТ", "в крови — чужие частицы", 4f);
            Prof.Appear(true);
            game.organism.viralLoad = 0.12f;
            yield return Wait(2.5f);
            Objective("Посмотри на температуру на запястье");
            yield return Say("Тревога иммунитета: в крови что-то чужое. Температура уже поднимается — видишь на запястье?", Mood.Serious);
            yield return Say("Найди нарушителя и отсканируй.", Mood.Neutral);
        }

        IEnumerator Discover()
        {
            Beat = 1;
            Bvr2Virus v = null;
            Objective("Найди чужую частицу и отсканируй");
            Prompt("Левый курок — сканировать", "ПКМ / F — сканировать");
            float t = 0;
            game.scanner.BeginObjective("virus");
            while (game.scanner.NeedsScan("virus"))
            {
                if (!v || !v.isActiveAndEnabled || !v.Alive || (game.Head - v.transform.position).sqrMagnitude > 45f * 45f)
                {
                    if (v) v.gameObject.SetActive(false);
                    v = Imm.Spawn(game.PlayerS + 14f, Random.Range(0f, 360f), 0.3f, 0.12f, 60f);
                }
                t += Time.deltaTime;
                if (v && t > 6f) Hud.SetCompass(v.transform.position, "чужак");
                if (autoplay && v) game.scanner.ForceScan("virus", v.transform.position);
                yield return null;
            }
            Hud.SetCompass(null, null); NoPrompt();
            yield return WaitKnowledge();
            if (v) v.gameObject.SetActive(false);
        }

        IEnumerator OpenVirus()
        {
            Beat = 2;
            // a big model of the virus in front of the player, the world slowed down
            var head = game.rig.head.transform;
            Vector3 f = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized; if (f.sqrMagnitude < 0.01f) f = head.forward;
            virusExhibit.SetParent(game.rig.transform, true);
            virusExhibit.position = head.position + f * 1.15f - Vector3.up * 0.08f; virusExhibit.rotation = Quaternion.LookRotation(f, Vector3.up);
            if (!restSaved) { halfARest = halfA.localPosition; halfBRest = halfB.localPosition; restSaved = true; }
            halfA.localPosition = halfARest; halfB.localPosition = halfBRest; rna.localScale = Vector3.one * 0.01f;
            virusExhibit.gameObject.SetActive(true);
            game.fx.Shock(virusExhibit.position, -f, new Color(0.65f, 1f, 0.35f), 0.1f, 1f, 0.5f);
            Bvr2Time.SlowMo(0.15f, 600f);
            Bvr2Environment.Current?.SetFocus(true); game.blood.SetFocus(virusExhibit.position, 0.9f);
            Objective("Раскрой оболочку вируса");
            Prompt("Зажми оба хвата и разведи руки", "Держи X (или крути колесо вверх) — раскрыть");
            yield return Say("Я поймал его в стоп-кадр. Раскрой оболочку — посмотрим, что внутри.", Mood.Neutral);
            float open = 0, d0 = -1;
            while (open < 1f)
            {
                if (XR)
                {
                    bool both = game.input.GripL && game.input.GripR;
                    float d = Vector3.Distance(game.rig.leftHand.position, game.rig.rightHand.position);
                    if (both) { if (d0 < 0) d0 = d; open = Mathf.Max(open, Mathf.Clamp01((d - d0) / 0.25f)); } else d0 = -1;
                }
                else if (game.input.FieldDelta > 0) open = Mathf.Min(1f, open + game.input.FieldDelta * 2.5f);
                if (autoplay) open += Time.deltaTime * 4f;
                ApplyOpen(open);
                yield return null;
            }
            ApplyOpen(1f);
            game.sound.Play("SFX_Reveal", 0.9f); Bvr2Haptics.Both(0.6f, 0.15f);
            game.fx.Burst(virusExhibit.position, new Color(1f, 0.6f, 0.9f), 30, 1.2f, 0.03f, 0.8f);
            NoPrompt();
            yield return Say("Внутри — его генетическая программа. Попав в клетку, вирус заставит её делать новые вирусы.", Mood.Serious);
            Objective("Шип вируса — скан");
            Prompt("Левый курок — сканировать шип", "ПКМ / F — сканировать шип");
            yield return Say("А теперь отсканируй шип на оболочке — это его «лицо».", Mood.Neutral);
            game.scanner.BeginObjective("antigen");
            while (game.scanner.NeedsScan("antigen"))
            {
                if (autoplay) game.scanner.ForceScan("antigen", antigenSpike.transform.position);
                yield return null;
            }
            NoPrompt();
            yield return WaitKnowledge();
            virusExhibit.gameObject.SetActive(false);
            Bvr2Time.Release(); Bvr2Environment.Current?.SetFocus(false); game.blood.ClearFocus();
            // predict
            if (autoplay) game.question.ForcedChoice = 0;
            yield return game.question.Ask("Как иммунитет узнаёт вирус?", new[] { "по шипам-антигенам на оболочке", "по цвету", "по скорости движения" }, 0);
            bool right = game.question.LastChoice == 0; if (right) CorrectPredictions++;
            yield return Say(right ? "Так и есть! К каждому антигену иммунитет подбирает свой ключ — антитело. Слесарь, только микроскопический." : "Нет — по шипам-антигенам. К каждому из них иммунитет подбирает свой ключ — антитело.", right ? Mood.Smile : Mood.Neutral);
        }

        void ApplyOpen(float k)
        {
            float e = Mathf.SmoothStep(0, 1, Mathf.Clamp01(k));
            halfA.localPosition = halfARest + Vector3.up * 0.16f * e; halfB.localPosition = halfBRest - Vector3.up * 0.16f * e;
            halfA.localRotation = Quaternion.Euler(-12f * e, 0, 0); halfB.localRotation = Quaternion.Euler(12f * e, 0, 0);
            rna.localScale = Vector3.one * Mathf.Lerp(0.01f, 1f, e);
            rna.Rotate(Vector3.up, 40f * Time.deltaTime, Space.Self);
        }

        IEnumerator Antibodies()
        {
            Beat = 3;
            game.antibodies.unlocked = true;
            Hud.Toast("+ СПОСОБНОСТЬ · АНТИТЕЛА", Bvr2Style.Ally, 2.8f);
            game.sound.Play("SFX_Reveal", 0.9f);
            yield return Say("Сканер запомнил антиген и теперь делает антитела. Держи левый курок на вирусе — и пометь его.", Mood.Smile);
            var list = new List<Bvr2Virus>();
            for (int i = 0; i < 3; i++) { var v = Imm.Spawn(game.PlayerS + 10f + i * 4f, i * 120f + 30f, 0.35f, 0.04f, 60f); if (v) list.Add(v); }
            Prompt("Левый курок на вирус — антитела", "ПКМ / F на вирус — антитела");
            int tagged = 0; Step = "антитела";
            while (tagged < list.Count)
            {
                tagged = 0; foreach (var v in list) if (v && v.Tagged) tagged++;
                Hud.SetObjective($"Пометь антителами вирусы: {tagged}/{list.Count}");
                Bvr2Virus next = null; foreach (var v in list) if (v && v.gameObject.activeSelf && !v.Tagged) { next = v; break; }
                Hud.SetCompass(next ? next.transform.position : (Vector3?)null, "вирус");
                if (autoplay && next) next.AddTag(1f);
                if (tagged >= 1 && !game.codex.Has("antibody")) game.Reveal("antibody", game.Head + game.rig.head.transform.forward * 2f);
                // a practice virus that got away (eaten, drifted off) is replaced by a fresh one ahead
                for (int i = 0; i < list.Count; i++)
                    if (list[i] && !list[i].Tagged && (!list[i].gameObject.activeSelf || !list[i].Alive || Vector3.Distance(list[i].transform.position, game.Head) > 45f))
                        list[i] = Imm.Spawn(game.PlayerS + 10f, Random.Range(0f, 360f), 0.3f, 0.04f, 60f);
                yield return null;
            }
            Hud.SetCompass(null, null); NoPrompt();
            yield return WaitKnowledge();
        }

        IEnumerator SignalBeat()
        {
            Beat = 4;
            Imm.Deploy(3, game.rig.head.transform);
            game.sound.Play("SFX_Reveal", 0.8f);
            yield return Say("Подоспели макрофаги — клетки-пожиратели. Укажи им цель — это Сигнал.", Mood.Smile);
            game.abilities.signalUnlocked = true; game.abilities.SetMode(Bvr2Abilities.Mode.Signal);
            Hud.Toast("+ СПОСОБНОСТЬ · СИГНАЛ", new Color(0.7f, 1f, 0.45f), 2.6f);
            Prompt("Правый курок на вирус — Сигнал · в такт сердцу — сильнее", "ЛКМ на вирус — Сигнал · в такт сердцу — сильнее");
            if (Imm.Alive < 3) for (int i = Imm.Alive; i < 3; i++) { var v = Imm.Spawn(game.PlayerS + 9f + i * 3f, i * 120f, 0.3f, 0.04f, 60f); if (v) v.AddTag(1f); }
            Step = "сигнал"; int start = Imm.Killed; float t = 0, auto = 0;
            while (Imm.Killed - start < 3 && Imm.Alive > 0)
            {
                t += Time.deltaTime;
                Hud.SetObjective($"Наведи макрофагов на помеченные вирусы: {Imm.Killed - start}/3");
                var target = Imm.NearestVirus(game.Head, 60f, false);
                Hud.SetCompass(target ? target.transform.position : (Vector3?)null, "вирус");
                if ((autoplay || t > 50f) && target) { auto += Time.deltaTime; if (auto > 0.8f) { auto = 0; Imm.Signal(target.transform.position, false); } }
                if (Imm.KilledTagged > 0 && !game.codex.Has("phagocytosis")) game.Reveal("phagocytosis", game.Head + game.rig.head.transform.forward * 2f);
                yield return null;
            }
            Hud.SetCompass(null, null); NoPrompt();
            if (!game.codex.Has("phagocytosis")) game.Reveal("phagocytosis", game.Head + game.rig.head.transform.forward * 2f);
            yield return WaitKnowledge();
            yield return Say("Помеченный вирус съедается в разы быстрее — это опсонизация. А непомеченный может и вырваться.", Mood.Neutral);
        }

        /// <summary>
        /// The battle — «Линия обороны» (reworked 09.11 after playtest: chasing virions while swimming was awkward).
        /// Synchronised with a macrophage, the player stands still at the centre of the vessel facing upstream; the
        /// blood brings the virions straight at them on every heartbeat (<see cref="Bvr2Rhythm"/>): cyan ones are cut
        /// with the left hand, pink with the right, gold ones (already tagged by antibodies — opsonisation) with
        /// either. Wave 2 adds swing arrows, wave 3 red blood cells that must not be hit. A missed virion lands on the
        /// wall behind — infection and fever rise. The heart is paced faster each wave (stress).
        /// </summary>
        IEnumerator Waves()
        {
            Beat = 5;
            var o = game.organism; var rh = game.rhythm;
            if (Mathf.Abs(game.PlayerS - arenaS) > 30f) Arrive(arenaS, 0.8f);
            game.sound.Mood("tension");
            if (!game.codex.Has("macrophage")) { game.Reveal("macrophage", game.Head + game.rig.head.transform.forward * 2f); yield return WaitKnowledge(); }
            StandFacingUpstream();
            yield return Say("Это была разведка. Сейчас пойдёт волна — и я подключаю тебя к макрофагу: обе руки станут фагоцитами.", Mood.Surprised);
            BeginLine();
            yield return Say("Стой на месте: кровь сама несёт их на тебя, на каждый удар сердца. Голубые руби левой рукой, розовые — правой. Насквозь и с размаху!", Mood.Smile);
            string[] intro = {
                "",
                "Теперь у вирусов стрелки: бей в ту сторону, куда показывает стрелка. А золотые уже облеплены антителами — их бери любой рукой. Это опсонизация в деле!",
                "Внимание: с кровью летят и эритроциты. Их не трогай — свои! Бей только вирусы." };
            float[] bpm = { 72f, 86f, 100f };
            for (int w = 0; w < 3; w++)
            {
                Wave = w + 1; Step = $"волна {Wave}";
                if (w > 0) yield return Say(intro[w], w == 1 ? Mood.Smile : Mood.Serious);
                // one banner per wave: its number + the rule to remember (the prompt line is hidden in this layout)
                string rule = w == 1 ? C("стрелка — сторона удара", "золотые — вдвое больше очков") : w == 2 ? "эритроциты не трогай!" : C("голубые — левой · розовые — правой", "наведи на вирус и нажми ЛКМ");
                Hud.Title($"ВОЛНА {Wave}", rule, 2.4f); game.sound.Play("BVR2_Alarm", 0.55f);
                rh.Play(Bvr2Rhythm.MakeWave(w, 309 + w), bpm[w]);
                while (rh.Pending > 0)
                {
                    Hud.SetObjective($"Волна {Wave}/3  ·  {rh.Score} очк.  ·  точность {Mathf.RoundToInt(rh.Accuracy * 100)} %  ·  заражение {Mathf.RoundToInt(o.viralLoad * 100)} %  ·  {o.temperature:0.0}°");
                    yield return null;
                }
                game.sound.Play("SFX_Success_Step", 0.9f);
                Hud.Toast($"ВОЛНА {Wave}: {rh.Score} ОЧК. · КОМБО ×{rh.BestCombo}", Bvr2Style.Good, 2.6f);
                if (w == 0) yield return Say(rh.Accuracy > 0.8f ? "Чисто сработано! Слышишь? Сердце разгоняется — организм мобилизуется. Следующая будет быстрее." : "Отбились! Сердце разгоняется — организм мобилизуется. Следующая будет быстрее.", Mood.Smile);
                else if (w == 1) yield return Say("Держись! Последняя волна — самая плотная.", Mood.Serious);
                yield return FeverAtBreak();
                yield return Wait(0.6f);
            }
        }

        IEnumerator FeverAtBreak()
        {
            if ((!feverObserved && game.organism.temperature < 37.6f) || game.codex.Has("fever")) yield break;
            game.Reveal("fever", game.Head + game.rig.head.transform.forward * 2.2f);
            yield return WaitKnowledge();
        }

        /// <summary>The player is placed at the centre of the vessel facing upstream and held still.</summary>
        void StandFacingUpstream()
        {
            float s = game.PlayerS;
            game.swimmer.Teleport(game.vessel.Centre(s), -game.vessel.Tangent(s));
            game.swimmer.frozen = true;
        }

        void BeginLine()
        {
            var rh = game.rhythm;
            if (rh.Active) return;
            rh.autoplay = autoplay; rh.Begin(); Step = "линия обороны";
            // a clear stage: the objective bar moves out of the lanes (the score board shows the progress), fewer cells around
            Hud.TopHidden = true; Hud.CommCompact = true;
            if (bloodDensity < 0) bloodDensity = game.blood.density;
            game.blood.density = bloodDensity * 0.3f;
            // keep the note corridor clear: cells are pushed out of a tube from the eyes to the spawn point
            var look = Vector3.ProjectOnPlane(game.rig.head.transform.forward, Vector3.up).normalized;
            game.blood.SetFocus(game.Head + look * (rh.spawnDistance + 2f), 1.5f, 40f);
            Hud.Title("ЛИНИЯ ОБОРОНЫ", "ты — макрофаг", 2.5f);
            Prompt("Руби вирусы взмахом: голубые — левой, розовые — правой", "Наведи на вирус и нажми ЛКМ");
            rh.OnComboMilestone -= ComboCheer; rh.OnComboMilestone += ComboCheer;
            rh.OnMiss -= MissWince; rh.OnMiss += MissWince;
            rh.OnCellHit -= CellWorry; rh.OnCellHit += CellWorry;
        }

        float bloodDensity = -1f;
        void RestoreStage()
        {
            Hud.TopHidden = false; Hud.CommCompact = false; game.blood.ClearFocus();
            if (bloodDensity >= 0) { game.blood.density = bloodDensity; bloodDensity = -1f; }
        }

        void ComboCheer(int n)
        {
            if (!Running) return;
            Hud.Toast($"КОМБО ×{n}!", Bvr2Style.Knowledge, 1.2f);
            // the face cheers every time; a spoken cheer at most every 12 s, cycling through the phrases
            if (Time.unscaledTime - lastCheerBark < 12f) { Prof.React(Reaction.Cheer); return; }
            lastCheerBark = Time.unscaledTime;
            if (n % 20 == 0) Prof.Bark(Next(ref bigCheer, "Вот это ритм!", "Ты прирождённый макрофаг!", "Ни одного не пропустил!"), Reaction.Cheer);
            else Prof.Bark(Next(ref smallCheer, "Чисто!", "Красота!", "Так их!", "Ха! Отлично!"), Reaction.Cheer);
        }

        int missStreak, adviceIdx, missIdx, bigCheer, smallCheer; float lastMissBark, lastAdvice = -100f, lastCheerBark = -100f;
        /// <summary>The phrases in turn (no repeats until all were used).</summary>
        static string Next(ref int i, params string[] options) => options[i++ % options.Length];
        void MissWince()
        {
            if (!Running) return;
            missStreak++;
            if (Time.unscaledTime - lastMissBark < 6f) { Prof.React(Reaction.Wince); return; }
            lastMissBark = Time.unscaledTime;
            if (missStreak >= 3 && Time.unscaledTime - lastAdvice > 20f) { missStreak = 0; lastAdvice = Time.unscaledTime; Prof.Bark(Next(ref adviceIdx, "Не спеши — бей, когда вирус у руки!", "Жди, пока подлетит к кольцу, — и с размаху!", "Спокойнее! Бей в такт сердцу."), Reaction.Wince); }
            else Prof.Bark(Next(ref missIdx, "Ай, проскочил!", "Мимо…", "Ох, один ушёл!"), Reaction.Wince);
        }

        void CellWorry() { if (Running) Prof.Bark(Pick("Это эритроцит — свой!", "Эритроциты не трогай!"), Reaction.Worry); }

        /// <summary>The end of the defence: synchronisation off, the results.</summary>
        IEnumerator Synchronise()
        {
            Beat = 6;
            var rh = game.rhythm;
            if (!rh.Active)
            {
                // debug start at this beat: one short wave
                if (!game.codex.Has("macrophage")) game.codex.Discover("macrophage");
                StandFacingUpstream(); BeginLine();
                rh.Play(Bvr2Rhythm.MakeWave(0, 77), 80f);
                while (rh.Pending > 0) yield return null;
                yield return FeverAtBreak();
            }
            SyncEaten = rh.Cuts; BestCombo = rh.BestCombo; Accuracy = rh.Accuracy;
            rh.OnComboMilestone -= ComboCheer; rh.OnMiss -= MissWince; rh.OnCellHit -= CellWorry;
            rh.End();
            game.swimmer.frozen = false; game.organism.Pace(0);
            RestoreStage();
            Hud.SetCompass(null, null); NoPrompt();
            game.sound.Mood("recovery"); game.organism.stressDrive = 0;
            Imm.ClearSpots();
            Hud.Toast($"УНИЧТОЖЕНО ВИРУСОВ: {SyncEaten}  ·  ТОЧНОСТЬ {Mathf.RoundToInt(Accuracy * 100)} %  ·  КОМБО ×{BestCombo}", Bvr2Style.Good, 3.2f);
            yield return Say(Accuracy > 0.85f ? "Синхронизация снята. Ну и мясорубка! Макрофаги после такого боя обычно просят отпуск." : "Синхронизация снята — линия устояла. Температура скоро спадёт.", Mood.Smile);
        }

        IEnumerator Debrief()
        {
            Beat = 7;
            Objective("Глава 3 пройдена");
            bool loadStar = PeakLoad < 0.45f;
            bool skillStar = Accuracy >= 0.8f || BestCombo >= 20;
            Stars = 1 + (loadStar ? 1 : 0) + (skillStar ? 1 : 0);
            string[] heads = { "ВИРУС", "АНТИТЕЛА И ФАГОЦИТОЗ", "ЛИХОРАДКА" };
            string[] bodies = {
                "белковая оболочка + генетическая программа\nшипы на оболочке — антигены\nразмножается только внутри клеток",
                "антитело подходит к антигену,\nкак ключ к замку, и метит вирус\nмакрофаг поглощает и переваривает\nпомеченного — быстрее",
                "иммунитет поднимает температуру\nвирусам хуже, иммунитету легче\nвыше 38,5 °C — к врачу" };
            string why = $"★ глава пройдена   {(loadStar ? "★" : "☆")} заражение не выше 45 % (было {Mathf.RoundToInt(PeakLoad * 100)} %)   {(skillStar ? "★" : "☆")} точность ≥ 80 % или комбо ≥ 20 (было {Mathf.RoundToInt(Accuracy * 100)} %, ×{BestCombo})";
            board = ShowBoard("ГЛАВА 3 · ПЕРВЫЙ КОНТАКТ — ПРОЙДЕНА", Stars, heads, bodies, why);
            yield return BoardIn(board);
            yield return Say(Stars == 3 ? "Три звезды! Если бы иммунитет вручал медали — одна была бы твоя." : "Линия выстояла! А на все три звезды можно замахнуться в следующий раз.", Mood.Smile);
            yield return WaitContinue();
            yield return BoardOut(board);
            if (autoplay) game.question.ForcedChoice = 0;
            yield return game.question.Ask("Зачем нужны антитела?", new[] { "метят вирус, чтобы его быстрее нашли и съели", "сами переваривают вирус", "переносят кислород" }, 0, "ПРОВЕРЬ СЕБЯ");
            yield return Say(game.question.LastChoice == 0 ? "Правильно! Антитела — это метки и «наручники», а съедают пойманных фагоциты." : "Нет: антитела метят и склеивают вирусы, а переваривают их фагоциты.", Mood.Neutral);
            Finished = true;
            Objective("Глава 3 пройдена");
            if (autoplay) yield break;
            if (board) { Destroy(board.gameObject); board = null; }
            yield return WhatNext("Плавай сколько хочешь. Сигнал и антитела работают.");
        }

        // ---------------- debug hooks -------------------------------------------------------
        public void DebugOpen() { ApplyOpen(1f); }
        public void DebugTagAll() { foreach (var v in Imm.viruses) if (v.gameObject.activeSelf && v.Alive) v.AddTag(1f); }
        public void DebugSignalNearest() { var v = Imm.NearestVirus(game.Head, 60f, false); if (v) Imm.Signal(v.transform.position, Imm.OnTheBeat); }
        public void DebugCutNext() { game.rhythm?.DebugCutNext(); }
        public void DebugAutoplay(int on) { if (game.rhythm) game.rhythm.autoplay = on != 0; }
        public void DebugLookAtNearest() { var v = Imm.NearestVirus(game.Head, 80f, false); if (v) game.rig.LookAt(v.transform.position); }
        public void DebugSpawn(int n) { for (int i = 0; i < n; i++) Imm.Spawn(game.PlayerS + Random.Range(4f, 14f), Random.Range(0f, 360f), Random.Range(0.1f, 0.4f), 0.4f, 20f); }
    }
}
