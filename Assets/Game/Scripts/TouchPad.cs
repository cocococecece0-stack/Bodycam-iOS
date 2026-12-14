using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.SceneManagement;
using Game.UI;
using Game.Match;
using FingerTouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using Phase = UnityEngine.InputSystem.TouchPhase;
using System.Collections.Generic;

namespace Game
{
    [DefaultExecutionOrder(-500)]
    public sealed class TouchPad : MonoBehaviour
    {
        public static bool Active => Application.platform == RuntimePlatform.IPhonePlayer;
        public static Vector2 Move, Look, Point;
        public static bool Tap;
        static readonly HashSet<Key> held = new(), down = new(), up = new();
        public static bool Press(Key k) => down.Contains(k);
        public static bool Hold(Key k) => held.Contains(k);
        public static bool Released(Key k) => up.Contains(k);
        public static float Margin => Active ? Screen.safeArea.xMin / Osd.Scale : 0;
        const Key Stick = Key.W, View = Key.Y, Shoot = Key.X;
        readonly Dictionary<int, Key> fingers = new();
        readonly List<(Rect rect, Key key, string label)> buttons = new();
        Vector2 origin;
        bool walking, aiming;
        int context = -1;
        float left, right, bottom;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (!Active) return;
            Application.targetFrameRate = 60;
            var go = new GameObject("Touch controls");
            DontDestroyOnLoad(go);
            go.AddComponent<TouchPad>();
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() { ResetInput(); EnhancedTouchSupport.Disable(); }
        void ResetInput()
        {
            fingers.Clear(); held.Clear(); down.Clear(); up.Clear();
            Move = Look = Vector2.zero;
            Tap = aiming = false;
        }
        void OnApplicationPause(bool paused)
        {
            ResetInput();
            var m = MatchManager.Instance;
            if (paused && m != null && m.State != MatchState.Menu && m.State != MatchState.MatchEnd)
                m.SetPaused(true);
        }

        void Add(float x, float y, Key key, string label, float width = 132, float height = 106)
            => buttons.Add((new Rect(x,y,width,height), key,label));

        void Layout(string scene, MatchManager m)
        {
            buttons.Clear();
            walking = false;
            left = Margin + 22;
            right = Screen.safeArea.xMax / Osd.Scale - 22;
            bottom = 1058 - Screen.safeArea.yMin / Osd.Scale;
            float top = 18 + (Screen.height - Screen.safeArea.yMax) / Osd.Scale;
            if (scene == "Menu" || (m != null && m.State == MatchState.Menu)) return;
            if (m != null)
            {
                if (m.Paused)
                {
                    Add(left, bottom-110, Key.F1,"STAGES",220);
                    Add(right-220,bottom-110,Key.Backspace,"MATCH",220);
                    Add(Osd.Width/2-130,550,Key.Escape,"RESUME",260);
                    return;
                }
                if (m.State == MatchState.MatchEnd)
                {
                    Add(Osd.Width/2-150,bottom-118,Key.Enter,"MATCH MENU",300);
                    return;
                }
                Add(right-132,top+135,Key.Escape,"II");
                Add(left,top+135,Key.Tab,"SCORE");
                if (m.BuyOpen)
                {
                    for (int j=0;j<6;j++) Add(right-310+(j%2)*150,330+(j/2)*124,Key.Digit1+j,(j+1).ToString(),140);
                    Add(right-310,712,Key.B,"CLOSE",290);
                    return;
                }
                if (m.autoplay || m.Player == null || !m.Player.Alive)
                {
                    Add(right-200,bottom-110,m.autoplay ? Key.F9 : Shoot,m.autoplay ? "PLAY" : "NEXT",200);
                    return;
                }
                if (m.mode == GameMode.Defuse) Add(left+144,top+135,Key.B,"BUY");
                Add(left,335,Key.Q,"<");
                Add(left+144,335,Key.E,">");
                Add(left,462,Shoot,"FIRE",186,136);
                Add(right-144,335,Key.F,"USE",144);
                Add(right-186,468,Shoot,"FIRE",186,158);
                Add(right-346,517,Key.Z,"AIM",145);
                Add(right-144,642,Key.Space,"JUMP",144);
                Add(right-300,642,Key.C,"LOW",144);
                Add(right-144,760,Key.R,"LOAD",144);
                Add(right-300,760,Key.V,"MODE",144);
                Add(right-456,760,Key.Digit2,"2",144);
                Add(right-612,760,Key.Digit1,"1",144);
                Add(left+300,335,Key.T,"VIEW");
                walking = true;
                return;
            }
            Add(right-165,top,Key.F1,"STAGES",165);
            if (scene == "Stage2_ModelViewer")
            {
                Add(left,480,Key.LeftArrow,"<");
                Add(right-132,480,Key.RightArrow,">");
                Add(right-132,610,Key.I,"+");
                Add(right-132,730,Key.O,"-");
                Add(left,610,Key.UpArrow,"PREV");
                Add(left,730,Key.DownArrow,"NEXT");
                Add(left,bottom-110,Key.Space,"PARTS",170);
                Add(left+180,bottom-110,Key.R,"SPIN");
                Add(left+322,bottom-110,Key.L,"LIGHT");
                Add(left+464,bottom-110,Key.M,"MAP");
                Add(left+606,bottom-110,Key.F,"FIT");
                Add(left+748,bottom-110,Key.B,"LENS");
                Add(left+890,bottom-110,Key.Escape,"ALL");
                return;
            }
            walking = true;
            if (scene == "Stage3_Arena")
            {
                Add(right-170,300,Key.F,"FLY / GO",170);
                Add(right-132,420,Key.E,"UP");
                Add(right-132,540,Key.Q,"DOWN");
                Add(right-276,670,Key.LeftBracket,"<");
                Add(right-132,670,Key.RightBracket,">");
                Add(right-276,790,Key.M,"MAP");
                Add(right-132,790,Key.B,"LENS");
            }
            else
            {
                for(int i=0;i<9;i++) Add(right-420+i%3*140,285+i/3*116,Key.Digit1+i,(i+1).ToString());
                Add(right-420,640,Key.Digit0,"ALL");
                Add(right-280,640,Key.Tab,"SPLIT");
                Add(right-140,640,Key.H,"HELP");
            }
        }

        void Update()
        {
            var m = MatchManager.Instance;
            var scene = SceneManager.GetActiveScene();
            int next = scene.handle*10 + (m == null ? 0 : m.Paused ? 1 : m.BuyOpen ? 2 : m.State == MatchState.Menu ? 3 : m.State == MatchState.MatchEnd ? 4 : 5);
            if (next != context) { ResetInput(); context = next; }
            Layout(scene.name,m);
            held.Clear(); down.Clear(); up.Clear();
            Tap = false;
            Move = Look = Vector2.zero;
            foreach (var t in FingerTouch.activeTouches)
            {
                int id = t.touchId;
                Vector2 p = new Vector2(t.screenPosition.x, Screen.height-t.screenPosition.y)/Osd.Scale;
                if (t.phase == Phase.Began)
                {
                    Key action = View;
                    foreach (var b in buttons) if (b.rect.Contains(p)) { action = b.key; break; }
                    if (action == View && walking && p.x < Osd.Width*.45f && p.y > 480 && !fingers.ContainsValue(Stick))
                    { action = Stick; origin = p; }
                    if (action == View) { Tap = true; Point = p; }
                    if (action == Key.Z) aiming = !aiming;
                    fingers[id] = action;
                    down.Add(action);
                }
                if (!fingers.TryGetValue(id,out var k)) continue;
                if (t.phase == Phase.Ended || t.phase == Phase.Canceled)
                {
                    fingers.Remove(id);
                    if (t.phase == Phase.Ended) up.Add(k);
                    continue;
                }
                held.Add(k);
                if (k == Stick)
                {
                    Move = Vector2.ClampMagnitude(new Vector2(p.x-origin.x,origin.y-p.y)/135,1);
                    if (Move.y > .90f) held.Add(Key.LeftShift);
                }
                if ((k == View || k == Shoot) && t.phase == Phase.Moved) Look += t.delta / Osd.Scale;
            }
            if (aiming) held.Add(Key.Z);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            int old = GUI.depth;
            GUI.depth = -100;
            foreach (var b in buttons)
            {
                var c = Hold(b.key) ? Osd.Green : Osd.White;
                Osd.Box(b.rect,new Color(.01f,.03f,.04f,.56f));
                Osd.Frame(b.rect,new Color(c.r,c.g,c.b,.52f),3);
                Osd.Label(b.rect,b.label,c,30,TextAnchor.MiddleCenter);
            }
            if (walking)
            {
                Vector2 center = Hold(Stick) ? origin : new Vector2(left+180,bottom-275);
                Osd.Frame(new Rect(center.x-130,center.y-130,260,260),Osd.Dim);
                Osd.Box(new Rect(center.x+Move.x*100-30,center.y-Move.y*100-30,60,60),Osd.Dim);
            }
            GUI.depth = old;
        }
    }
}
