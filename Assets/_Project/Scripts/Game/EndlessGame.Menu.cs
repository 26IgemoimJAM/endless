using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Endless.Game
{
    // The game selector at the top right (menu.js). It pauses everything while open, and keeps the
    // round and pace when a game is picked. Drawn flat in front of the camera with the same canvas.
    public partial class EndlessGame
    {
        [Header("Game menu")]
        [Tooltip("The game selector at the top right (also on Esc). Turn it off to play straight through.")]
        [SerializeField] bool showMenu = true;

        bool menuOpen;
        /// <summary>The menu took this frame's click or key, so the game must not.</summary>
        bool menuUsed;
        int menuFocus = -1;
        Vector2 menuMouse;

        const float MenuWidth = 250f, MenuRow = 37f, MenuHeader = 40f, MenuPad = 7f;
        static readonly Dictionary<string, string> menuIcons = new Dictionary<string, string>
        {
            { "ready", "M4 6h16M4 12h16M4 18h16" },
            { "undo", "M4 4v6h6M4 10a8.5 8.5 0 1 1 0 5" }, // the clear button of the path game
            { "pull", "M3 5v14M3 12c4-10 8 10 12 0h6m-4-4 4 4-4 4" },
            { "drop", "M3 12h6v6H3zM9 12h6v6H9zM15 12h6v6h-6zM9 6h6v6H9z" },
            { "lights", "M9 17c0-3-4-4-4-8a7 7 0 0 1 14 0c0 4-4 5-4 8zM10 21h4M12 17v-6m-2-2 2 2 2-2" },
            { "arrows", "M2 12h20M12 2v20M5 9l-3 3 3 3M19 9l3 3-3 3M9 5l3-3 3 3M9 19l3 3 3-3" },
            { "hammer", "M3 19 13 9l2 2L5 21zM9 5l4-3 9 9-3 4z" },
            { "path", "M2 18h3c4 0 3-8 7-8s3 8 7 8h3M17 12V3l5 2-5 2" },
            { "pipes", "M3 6h10a5 5 0 0 1 5 5v10M3 12h9v9M3 4v10M10 21h10" },
            { "maze", "M3 16V3h18v18H3v-2m4-3V7h10v10H7m4-4v-2h6" },
            { "runner", "M3 21 8 3h8l5 18M12 4v3m0 4v3m0 4v3" },
            { "tower", "M8 22V2h8v20M3 20h5M16 15h5M3 10h5M16 5h5" },
            { "cubes", "M12 3l8 4.5v9L12 21l-8-4.5v-9zM4 7.5l8 4.5 8-4.5M12 12v9" },
            { "flight", "M12 4v13M12 7 2 12l3 5 7-4 7 4 3-5zM9 21l3-4 3 4" },
        };

        bool MenuAvailable => showMenu && mode != "burst" && mode != EndingId && mode != "idle" && mode != "load" && mode != "lost" && mode != "off" && mode != "over" && mode != "retry";

        // Screen-aligned canvas units, origin at the centre.
        Rect ToggleRect => new Rect(w / scale / 2f - 16f - 190f, -h / scale / 2f + 14f, 190f, 36f);
        Rect PanelRect
        {
            get
            {
                var t = ToggleRect;
                return new Rect(t.xMax - MenuWidth, t.yMax + 8f, MenuWidth, MenuHeader + stageList.Count * MenuRow + MenuPad);
            }
        }
        Rect RowRect(int i)
        {
            var p = PanelRect;
            return new Rect(p.x + MenuPad, p.y + MenuHeader + i * MenuRow, p.width - 2f * MenuPad, MenuRow - 3f);
        }

        void SetMenu(bool open)
        {
            menuOpen = open;
            ClearControls();
            if (drag != null) Release();
            if (open)
            {
                menuFocus = Mathf.Max(0, stageList.IndexOf(stage));
                synth.StopAll();
                if (HasBgm) music.Pause();
            }
            else if (HasBgm) music.UnPause();
        }

        void Choose(int i)
        {
            SetMenu(false);
            SelectStage(stageList[i]);
        }

        void MenuInput()
        {
            menuUsed = false;
            if (!MenuAvailable)
            {
                if (menuOpen) SetMenu(false);
                return;
            }
#if UNITY_EDITOR
            if (DebugIgnoreMouse) return;
#endif
            var mouse = new Vector2((Input.mousePosition.x - w / 2f) / scale, -(Input.mousePosition.y - h / 2f) / scale);
            if (Input.GetMouseButtonDown(0))
            {
                if (ToggleRect.Contains(mouse)) { menuUsed = true; SetMenu(!menuOpen); }
                else if (menuOpen)
                {
                    menuUsed = true;
                    int hit = RowAt(mouse);
                    if (hit >= 0) Choose(hit);
                    else if (!PanelRect.Contains(mouse)) SetMenu(false);
                }
            }
            else if (menuOpen && mouse != menuMouse && RowAt(mouse) >= 0) menuFocus = RowAt(mouse);
            menuMouse = mouse;

            if (Input.GetKeyDown(KeyCode.Escape)) { menuUsed = true; SetMenu(!menuOpen); }
            if (!menuOpen) return;
            menuUsed = true;
            int count = stageList.Count;
            if (Input.GetKeyDown(KeyCode.DownArrow)) menuFocus = (menuFocus + 1) % count;
            if (Input.GetKeyDown(KeyCode.UpArrow)) menuFocus = (menuFocus + count - 1) % count;
            if (Input.GetKeyDown(KeyCode.Home)) menuFocus = 0;
            if (Input.GetKeyDown(KeyCode.End)) menuFocus = count - 1;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Choose(menuFocus);
        }

        int RowAt(Vector2 p)
        {
            for (int i = 0; i < stageList.Count; i++) if (RowRect(i).Contains(p)) return i;
            return -1;
        }

        /// <summary>Draws on a plane this far (m) in front of the camera, where one unit covers `scale` pixels.</summary>
        void FaceScreen(float distance)
        {
            float size = 2f * distance * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / h * scale;
            var t = cam.transform;
            var world = Matrix4x4.TRS(t.position + t.forward * distance, t.rotation, Vector3.one * size);
            cv.SetMatrix(neonRenderer.transform.worldToLocalMatrix * world);
        }

        void DrawMenu()
        {
            if (!MenuAvailable || cameraBlend < .999f) return;
            cv.Save();
            FaceScreen(4f);

            var toggle = ToggleRect;
            bool hot = menuOpen || toggle.Contains(menuMouse);
            Color text = Glow(Hex(0xe1fbea), .75f), accent = Glow(Green, .8f);
            if (menuOpen) cv.Rect(-w / scale / 2f - 5f, -h / scale / 2f - 5f, w / scale + 10f, h / scale + 10f, 0f, new Color(0f, 0f, 0f, .55f));
            cv.Rect(toggle.x, toggle.y, toggle.width, toggle.height, 18f, HexA(0x05130b, .93f));
            cv.StrokeRect(toggle.x, toggle.y, toggle.width, toggle.height, 18f, hot ? accent : Hex(0x245335), 1.2f);
            Icon(stage != null ? stage.id : "ready", toggle.x + 12f, toggle.center.y - 9f, 18f, accent);
            MenuText(stage != null ? stage.name : "게임 선택", toggle.x + 40f, toggle.center.y, 14f, text);
            float ax = toggle.xMax - 20f, ay = toggle.center.y, dir = menuOpen ? -1f : 1f;
            cv.MoveTo(ax - 5f, ay - 2.5f * dir);
            cv.LineTo(ax, ay + 2.5f * dir);
            cv.LineTo(ax + 5f, ay - 2.5f * dir);
            cv.StrokePath(text, 1.6f, true);

            if (menuOpen)
            {
                var p = PanelRect;
                cv.Rect(p.x, p.y, p.width, p.height, 15f, Hex(0x06120b));
                cv.StrokeRect(p.x, p.y, p.width, p.height, 15f, Hex(0x265739), 1.2f);
                MenuText("게임 선택", p.x + 18f, p.y + 20f, 14f, text);
                MenuText("일시정지", p.xMax - 18f - cv.Measure("일시정지", 12f), p.y + 20f, 12f, Hex(0x87b799));
                cv.Line(p.x + MenuPad, p.y + MenuHeader - 4f, p.xMax - MenuPad, p.y + MenuHeader - 4f, Hex(0x193824), 1f);
                for (int i = 0; i < stageList.Count; i++)
                {
                    var r = RowRect(i);
                    bool current = stageList[i] == stage;
                    if (current || i == menuFocus) cv.Rect(r.x, r.y, r.width, r.height, 9f, Hex(current ? 0x103e20 : 0x12351e));
                    if (i == menuFocus) cv.StrokeRect(r.x, r.y, r.width, r.height, 9f, Hex(0x2f7a4a), 1.2f);
                    Icon(stageList[i].id, r.x + 12f, r.center.y - 9f, 18f, current ? accent : Hex(0x7bc694));
                    MenuText(stageList[i].name, r.x + 42f, r.center.y, 14f, current ? accent : text);
                }
            }
            cv.Restore();
        }

        void MenuText(string text, float x, float y, float size, Color color) => cv.Text(text, x, y + size * .35f, size, color);

        // ------------------------------------------------------------------ icons

        /// <summary>Draws a 24 x 24 SVG path (M L H V C S A Z and their relative forms).</summary>
        void Icon(string id, float x, float y, float size, Color color)
        {
            if (!iconCache.TryGetValue(id, out var tokens)) iconCache[id] = tokens = Tokens(menuIcons[id]);
            cv.Save();
            cv.Translate(x, y);
            cv.Scale(size / 24f, size / 24f);
            Vector2 at = Vector2.zero, start = Vector2.zero, control = Vector2.zero;
            char op = 'M';
            bool open = false;
            int i = 0;
            void End(bool closed)
            {
                if (open) cv.StrokePath(color, 1.8f, true, closed);
                open = false;
            }
            void Begin()
            {
                if (open) return;
                cv.MoveTo(at.x, at.y);
                open = true;
            }
            while (i < tokens.Count)
            {
                if (tokens[i].op != 0) op = tokens[i++].op;
                bool relative = char.IsLower(op);
                var from = relative ? at : Vector2.zero;
                float Next() => tokens[i++].value;
                Vector2 Point() => from + new Vector2(Next(), Next());
                switch (char.ToUpperInvariant(op))
                {
                    case 'M':
                        End(false);
                        start = at = Point();
                        op = relative ? 'l' : 'L'; // further pairs are lines
                        break;
                    case 'L': Begin(); at = Point(); cv.LineTo(at.x, at.y); break;
                    case 'H': Begin(); at.x = from.x + Next(); cv.LineTo(at.x, at.y); break;
                    case 'V': Begin(); at.y = from.y + Next(); cv.LineTo(at.x, at.y); break;
                    case 'C':
                    case 'S':
                        Begin();
                        var a = char.ToUpperInvariant(op) == 'C' ? Point() : 2f * at - control;
                        control = Point();
                        at = Point();
                        cv.BezierTo(a.x, a.y, control.x, control.y, at.x, at.y, 10);
                        break;
                    case 'A':
                        Begin();
                        float r = Next();
                        i += 2; // second radius and rotation: all arcs here are round
                        bool large = Next() > .5f, sweep = Next() > .5f;
                        at = Point();
                        cv.SvgArcTo(r, large, sweep, at.x, at.y);
                        break;
                    case 'Z': End(true); at = start; break;
                }
            }
            End(false);
            cv.Restore();
        }

        readonly Dictionary<string, List<(char op, float value)>> iconCache = new Dictionary<string, List<(char, float)>>();

        static List<(char op, float value)> Tokens(string d)
        {
            var list = new List<(char, float)>();
            for (int i = 0; i < d.Length;)
            {
                if (char.IsLetter(d[i])) { list.Add((d[i++], 0f)); continue; }
                if (d[i] == ' ' || d[i] == ',') { i++; continue; }
                int s = i++;
                while (i < d.Length && (char.IsDigit(d[i]) || d[i] == '.')) i++;
                list.Add(('\0', float.Parse(d.Substring(s, i - s), CultureInfo.InvariantCulture)));
            }
            return list;
        }
    }
}
