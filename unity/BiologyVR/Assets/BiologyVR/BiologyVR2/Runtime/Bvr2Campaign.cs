using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>
    /// Runs the chapters in one scene (one long artery, each chapter further downstream).
    /// At start: the title screen and the main menu (<see cref="Bvr2MainMenu"/>: continue, new game, chapters,
    /// settings), unless a chapter was requested from the editor menu (PlayerPrefs "BVR2_StartChapter").
    /// Without a menu object the old in-artery chapter choice is used.
    /// </summary>
    public sealed class Bvr2Campaign : MonoBehaviour
    {
        public const string StartChapterKey = "BVR2_StartChapter";
        public Bvr2Game game;
        public List<Bvr2ChapterBase> chapters = new List<Bvr2ChapterBase>();
        public bool chapterMenu = true;
        public Bvr2MainMenu menu;
        public Bvr2ChapterBase Current { get; private set; }

        IEnumerator Start()
        {
            yield return null; // every component has run Start()
            // each chapter offers the next one at its end
            for (int i = 0; i < chapters.Count - 1; i++)
            {
                int next = chapters[i + 1].Number; chapters[i].nextTitle = chapters[i + 1].Title;
                chapters[i].onNextChapter = () => StartChapter(next);
            }
            int forced = PlayerPrefs.GetInt(StartChapterKey, -1); // 0 = the lab prelude
            if (Current && forced < 0) yield break; // a chapter was already started (debug bridge, tests): no title screen over it
            if (forced >= 0) { PlayerPrefs.DeleteKey(StartChapterKey); PlayerPrefs.Save(); StartChapter(forced); yield break; }
            if (!chapterMenu || chapters.Count < 2) { StartChapter(1); yield break; }
            if (menu) { menu.OpenTitle(); yield break; }
            yield return Menu();
        }

        IEnumerator Menu()
        {
            var v = game.vessel; game.swimmer.Teleport(v.Centre(14f), v.Tangent(14f));
            game.hud.Title("BIOLOGY VR", "путешествие внутри артерии", 3f);
            yield return new WaitForSecondsRealtime(4.2f);
            if (Current) yield break; // a chapter was started meanwhile (debug bridge, tests)
            var options = new string[chapters.Count];
            for (int i = 0; i < chapters.Count; i++) options[i] = chapters[i].Number == 0 ? $"пролог\n«{chapters[i].Title}»" : $"глава {chapters[i].Number}\n«{chapters[i].Title}»";
            yield return game.question.Ask("С какой главы начнём?", options, -1, "ВЫБОР ГЛАВЫ");
            if (Current || game.question.LastChoice < 0) yield break;
            StartChapter(chapters[Mathf.Clamp(game.question.LastChoice, 0, chapters.Count - 1)].Number);
        }

        public void StartChapter(int number) => StartChapter(number, 0);

        /// <summary>Start a chapter at a beat (debug bridge, tests); any other chapter is stopped first.</summary>
        public void StartChapter(int number, int beat)
        {
            Bvr2ChapterBase next = null;
            foreach (var c in chapters) if (c && c.Number == number) next = c;
            if (!next) next = chapters[0];
            foreach (var c in chapters) if (c && c != next) c.Stop();
            if (menu) menu.CloseForGame();
            if (!next.autoplay) Bvr2Save.Started(next.Number);
            Current = next; next.startBeat = beat; next.Begin();
        }

        /// <summary>Stop the running chapter and go back to the main menu (pause menu, end-of-chapter choice).</summary>
        public void ToMainMenu()
        {
            foreach (var c in chapters) if (c) c.Stop();
            Current = null;
            if (menu) menu.OpenMain(); else StartCoroutine(Menu());
        }

        /// <summary>Restart the current chapter from its beginning (pause menu).</summary>
        public void RestartCurrent()
        {
            if (!Current) return;
            StartChapter(Current.Number);
        }

        public void ResetProgress()
        {
            if (Current) ToMainMenu();
            foreach (var c in chapters) if (c) c.ClearResult();
            if (game.codex) game.codex.ResetFound();
            Bvr2Save.ResetProgress();
        }
    }
}
