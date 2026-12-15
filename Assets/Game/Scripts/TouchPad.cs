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
        public static bool Active => Application.platform == RuntimePlatform.IPhonePlayer || Application.platform == RuntimePlatform.Android;
        public static Vector2 Move, Look, Point;
        public static bool Tap, Closing;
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
            MobileOptions.Load();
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
            residual=Vector2.zero; panelFinger=-1;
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
            buttons.Clear(); round.Clear(); combat=false;
            walking = false;
            left = Margin + 22;
            right = Screen.safeArea.xMax / Osd.Scale - 22;
            bottom = 1058 - Screen.safeArea.yMin / Osd.Scale;
            float top = 18 + (Screen.height - Screen.safeArea.yMax) / Osd.Scale;
            if (scene == "Menu" || (m != null && m.State == MatchState.Menu))
            {
                Add(right-285,top+12,Options,"НАСТРОЙКИ",280,98);
                return;
            }
            if (m != null)
            {
                if (m.Paused)
                {
                    Add(Osd.Width/2-155,690,Options,"НАСТРОЙКИ",310);
                    Add(left, bottom-110, Key.F1,"STAGES",220);
                    Add(right-220,bottom-110,Key.Backspace,"MATCH",220);
                    Add(Osd.Width/2-130,550,Key.Escape,"ПРОДОЛЖИТЬ",260);
                    return;
                }
                if (m.State == MatchState.MatchEnd)
                {
                    Add(Osd.Width/2-150,bottom-118,Key.Enter,"MATCH MENU",300);
                    return;
                }
                Add(right-132,top+135,Key.Escape,"II");
                Add(left,top+135,Key.Tab,"СЧЁТ");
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
                Combat();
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

        const Key Options=Key.F10;
        int panelFinger=-1;
        Vector2 residual;
        bool combat;
        static MobileOptions.Profile Config => MobileOptions.P;
        bool Mirrored => combat && Config.mirror==1;
        Vector2 Base => new(Mirrored ? right-205 : left+205,bottom-232);
        readonly HashSet<Key> round=new();
        void Circle(Key key,string label,float inset,float height,float diameter,bool west=false)
        {
            float cx=west != Mirrored ? left+inset : right-inset;
            float d=diameter*Config.size;
            Add(cx-d/2,bottom-height-d/2,key,label,d,d);
            round.Add(key);
        }
        void Combat()
        {
            combat=walking=true;
            Circle(Key.Q,"<",78,570,112,true);
            Circle(Key.E,">",229,570,112,true);
            Circle(Key.T,"ВИД",381,570,108,true);
            Circle(Shoot,"",168,320,190);
            Circle(Key.Z,"",386,333,142);
            Circle(Key.Space,"",83,520,126);
            Circle(Key.C,"",90,113,124);
            Circle(Key.R,"",267,114,126);
            Circle(Key.F,"USE",276,540,124);
            Circle(Key.V,"РЕЖ",430,113,108);
            Circle(Key.Digit1,"1",482,280,98,true);
            Circle(Key.Digit2,"2",482,133,98,true);
        }
        static Vector2 Position(FingerTouch t)
            => new Vector2(t.screenPosition.x,Screen.height-t.screenPosition.y)/Osd.Scale;

        void Update()
        {
            var m=MatchManager.Instance;
            Closing=false;
            var scene=SceneManager.GetActiveScene();
            bool back=Application.platform==RuntimePlatform.Android && Keyboard.current!=null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (MobileOptions.Open)
            {
                if(back) { Closing=true; MobileOptions.Save(); panelFinger=-1; return; }
                foreach(var t in FingerTouch.activeTouches)
                {
                    if(t.phase==Phase.Began && panelFinger<0) panelFinger=t.touchId;
                    if(t.touchId!=panelFinger)continue;
                    if(t.phase==Phase.Ended || t.phase==Phase.Canceled) {panelFinger=-1;continue;}
                    MobileOptions.Panel(false,Position(t),t.phase==Phase.Began);
                    if(!MobileOptions.Open){panelFinger=-1;break;}
                }
                return;
            }
            int next=scene.handle*10+(m==null ? 0 : m.Paused ? 1 : m.BuyOpen ? 2 : m.State==MatchState.Menu ? 3 :
                m.State==MatchState.MatchEnd ? 4 : m.autoplay || m.Player==null || !m.Player.Alive ? 6 : 5);
            if(next!=context){ResetInput();context=next;}
            Layout(scene.name,m);
            held.Clear();down.Clear();up.Clear();Tap=false;
            Move=Look=Vector2.zero;
            if(back && (m==null || m.State==MatchState.Menu) && scene.name!="Menu")down.Add(Key.F1);
            Vector2 delta=Vector2.zero;
            bool tracking=false;
            foreach(var t in FingerTouch.activeTouches)
            {
                int id=t.touchId;
                Vector2 p=Position(t);
                if(t.phase==Phase.Began)
                {
                    Key action=View;
                    foreach(var b in buttons)
                    {
                        if(round.Contains(b.key) ? Vector2.Distance(b.rect.center,p)<=b.rect.width*.53f : b.rect.Contains(p))
                        {action=b.key;break;}
                    }
                    if(action==Options)
                    {
                        ResetInput();panelFinger=-1;MobileOptions.Show();return;
                    }
                    bool moveSide=Mirrored ? p.x>Osd.Width*.54f : p.x<Osd.Width*.46f;
                    if(action==View && walking && moveSide && p.y>480 && !fingers.ContainsValue(Stick))
                    {
                        action=Stick;
                        origin=Config.fixedStick==1 ? Base : p;
                    }
                    if(action==View){Tap=true;Point=p;}
                    if(action==Key.Z && Config.holdAim==0)aiming=!aiming;
                    fingers[id]=action;
                    down.Add(action);
                }
                if(!fingers.TryGetValue(id,out Key k))continue;
                if(t.phase==Phase.Ended || t.phase==Phase.Canceled)
                {
                    fingers.Remove(id);
                    if(t.phase==Phase.Ended) { up.Add(k); if(k==View || k==Shoot || k==Key.Z){ delta+=t.delta/Osd.Scale; tracking=true; } }
                    continue;
                }
                if(k!=Key.Z || Config.holdAim==1)held.Add(k);
                if(k==Stick)
                {
                    Vector2 v=new Vector2(p.x-origin.x,origin.y-p.y)/(126*Config.size);
                    Move=v.normalized*Mathf.InverseLerp(Config.dead,1,v.magnitude);
                    if(Config.run==1 && Move.y>.89f)held.Add(Key.LeftShift);
                }
                if(k==View || k==Shoot || k==Key.Z)
                {
                    tracking=true;
                    if(t.phase==Phase.Moved)delta+=t.delta/Osd.Scale;
                }
            }
            if(aiming)held.Add(Key.Z);
            // Filter displacement, not velocity, so a swipe has the same travel across frame rates.
            if(tracking)
            {
                residual+=delta;
                float portion=Config.smoothing<1 ? 1 : 1-Mathf.Exp(-1000*Time.unscaledDeltaTime/Config.smoothing);
                Vector2 step=residual*portion;
                residual-=step;
                Look=new Vector2(step.x,step.y*Config.vertical*(Config.invert==1 ? -1 : 1))*Config.speed;
            }
            else { Look=new Vector2(residual.x,residual.y*Config.vertical*(Config.invert==1 ? -1 : 1))*Config.speed; residual=Vector2.zero; }
        }

        static Texture2D disk,ring;
        static Texture2D Mask(bool edge)
        {
            var tex=new Texture2D(128,128,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[128*128];
            for(int i=0;i<pixels.Length;i++)
            {
                float r=new Vector2(i%128-63.5f,i/128-63.5f).magnitude;
                float a=Mathf.Clamp01(63.5f-r)*(edge ? Mathf.Clamp01(r-60) : 1);
                pixels[i]=new Color32(255,255,255,(byte)(a*255));
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);return tex;
        }
        internal static void Disc(Vector2 p,float d,Color color,bool edge=false)
        {
            if(disk==null){disk=Mask(false);ring=Mask(true);}
            float s=Osd.Scale;
            Color old=GUI.color;GUI.color=color;
            GUI.DrawTexture(new Rect((p.x-d/2)*s,(p.y-d/2)*s,d*s,d*s),edge ? ring : disk);
            GUI.color=old;
        }
        static void Line(Vector2 a,Vector2 b,float width,Color c)
        {
            Matrix4x4 saved=GUI.matrix;
            GUIUtility.RotateAroundPivot(Vector2.SignedAngle(Vector2.right,b-a),a*Osd.Scale);
            Osd.Box(new Rect(a.x,a.y-width/2,(b-a).magnitude,width),c);
            GUI.matrix=saved;
        }
        static void Icon(Rect r,Key key,string title,Color c)
        {
            Vector2 p=r.center;
            float d=r.width;
            void Stroke(float x,float y,float a,float b)
                => Line(p+new Vector2(x,y)*d,p+new Vector2(a,b)*d,d*.04f,c);
            switch(key)
            {
                case Shoot:
                    Disc(p,d*.49f,c,true);Disc(p,d*.15f,c);break;
                case Key.Z:
                    Disc(p,d*.43f,c,true);
                    Stroke(-.32f,0,-.14f,0);Stroke(.14f,0,.32f,0);
                    Stroke(0,-.32f,0,-.14f);Stroke(0,.14f,0,.32f);break;
                case Key.Space: case Key.C:
                    float sign=key==Key.Space ? 1 : -1;
                    Stroke(-.22f,0,0,-.22f*sign);Stroke(.22f,0,0,-.22f*sign);
                    Stroke(0,-.2f*sign,0,.21f*sign);Stroke(-.2f,.25f*sign,.2f,.25f*sign);break;
                case Key.R:
                    Disc(p,d*.45f,c,true);Stroke(.23f,-.02f,.24f,-.23f);Stroke(.23f,-.02f,.06f,-.12f);break;
                default: Osd.Label(r,title,c,Mathf.RoundToInt(d*.27f),TextAnchor.MiddleCenter);break;
            }
        }
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            int old=GUI.depth;GUI.depth=-100;
            if(MobileOptions.Open){MobileOptions.Panel(true);GUI.depth=old;return;}
            Color mint=new(.42f,1,.79f);
            foreach(var b in buttons)
            {
                bool on=Hold(b.key);
                if(round.Contains(b.key))
                {
                    Color ink=on ? mint : b.key==Shoot ? new Color(1,.66f,.47f) : Color.white;
                    ink.a=on ? 1 : Config.opacity;
                    Disc(b.rect.center,b.rect.width,new Color(.025f,.045f,.055f,ink.a*.58f));
                    Disc(b.rect.center,b.rect.width,ink,true);
                    Icon(b.rect,b.key,b.label,ink);
                }
                else
                {
                    Osd.Box(b.rect,new Color(.035f,.065f,.078f,.84f));
                    Osd.Box(new Rect(b.rect.x,b.rect.y,5,b.rect.height),mint);
                    Osd.Label(b.rect,b.label,on ? mint : Osd.White,28,TextAnchor.MiddleCenter);
                }
            }
            if(walking)
            {
                Vector2 p=Hold(Stick) ? origin : Base;
                float d=Config.size;
                Disc(p,286*d,new Color(.02f,.04f,.06f,.34f*Config.opacity));
                Disc(p,286*d,new Color(1,1,1,Config.opacity*.55f),true);
                mint.a=Config.opacity;
                Disc(p+new Vector2(Move.x,-Move.y)*101*d,86*d,mint);
                if(Hold(Key.LeftShift))Disc(p,306*d,mint,true);
            }
            GUI.depth=old;
        }
    }
}

