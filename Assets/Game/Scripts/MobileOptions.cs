using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Game.UI;

namespace Game
{
    // All coordinates share the HUD's 1080-high reference space.
    public static class MobileOptions
    {
        [System.Serializable]
        public class Profile
        {
            public float speed=1, vertical=.82f, focus=.54f, smoothing=12, dead=.11f;
            public float size=1, opacity=.72f, resolution=.88f, lens=.46f, noise=.16f;
            public int quality=1, fps=1, mirror, fixedStick, holdAim, invert, run=1, shadows=1, aa=1;
        }
        public static Profile P = new();
        public static bool Open {get; private set;}
        const string Storage="hx7.touch.v2";
        static readonly int[] rates={30,60,90,120};
        public static int Rate => rates[P.fps];
        static int tab, drag=-1;
        static float x,y,w,h;
        static bool paint, hit;
        static Vector2 point;
        static readonly Color mint=new(.42f,1,.79f);
        static readonly Color dark=new(.055f,.085f,.099f,.99f);
        static readonly Color soft=new(.65f,.73f,.75f);
        static readonly string[] tabs={"ОБЗОР","УПРАВЛЕНИЕ","ГРАФИКА"};
        static readonly string[] qualities={"ЭКО","БАЛАНС","ВЫСОКО"};
        static readonly string[] frames={"30","60","90","120"};
        static readonly string[] sides={"ПРАВАЯ","ЛЕВАЯ"}, stick={"ПЛАВАЮЩИЙ","ФИКС."}, aim={"КАСАНИЕ","УДЕРЖАНИЕ"};
        static readonly string[] toggle={"ВЫКЛ","ВКЛ"}, samples={"ВЫКЛ","2×","4×"};

        public static void Load()
        {
            JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Storage,"{}"),P);
            Apply();
        }
        static void Apply()
        {
            Application.targetFrameRate=Rate;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp)
            {
                rp.renderScale=P.resolution;
                rp.msaaSampleCount=1 << P.aa;
                rp.shadowDistance=P.shadows==0 ? 0 : P.quality==0 ? 20 : P.quality==1 ? 38 : 60;
            }
            QualitySettings.anisotropicFiltering=P.quality==2 ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
            QualitySettings.lodBias=P.quality==2 ? 1.6f : P.quality==1 ? 1.1f : .8f;
        }
        public static void Show() { Open=true; drag=-1; }
        public static void Save()
        {
            PlayerPrefs.SetString(Storage,JsonUtility.ToJson(P));
            PlayerPrefs.Save();
            Apply(); Open=false; drag=-1;
        }
        static void Text(Rect r,string t,int size,Color c,TextAnchor anchor=TextAnchor.MiddleCenter)
            => Osd.Label(r,t,c,size,anchor);
        static bool Button(Rect r,string label,bool selected=false)
        {
            if (paint)
            {
                Osd.Box(r,selected ? mint : new Color(.105f,.15f,.17f));
                Text(r,label,28,selected ? dark : Osd.White);
            }
            return hit && r.Contains(point);
        }
        static Rect Row(int i,string title)
        {
            float cy=y+201+i*h;
            if (paint)
            {
                Text(new Rect(x+32,cy,w*.41f,h),title,28,Osd.White,TextAnchor.MiddleLeft);
                Osd.Box(new Rect(x+32,cy+h-1,w-64,1),new Color(1,1,1,.13f));
            }
            return new Rect(x+w*.43f,cy+6,w*.57f-32,h-12);
        }
        static bool Select(int i,string title,ref int target,string[] labels)
        {
            Rect r=Row(i,title);
            float width=r.width/labels.Length;
            for(int k=0;k<labels.Length;k++)
                if(Button(new Rect(r.x+k*width,r.y,width-5,r.height),labels[k],target==k))
                {target=k;return true;}
            return false;
        }
        static void Slide(int i,string title,ref float value,float min,float max,bool ms=false)
        {
            Rect r=Row(i,title);
            r.width-=126;
            if(hit && r.Contains(point)) drag=i;
            if(!paint && drag==i)
                value=Mathf.Round(Mathf.Lerp(min,max,Mathf.InverseLerp(r.x+18,r.xMax-18,point.x))*100)/100;
            if(!paint)return;
            float t=Mathf.InverseLerp(min,max,value);
            float length=(r.width-36)*t;
            float mid=r.center.y;
            Osd.Box(new Rect(r.x+18,mid-4,r.width-36,8),new Color(.18f,.24f,.26f));
            Osd.Box(new Rect(r.x+18,mid-4,length,8),mint);
            TouchPad.Disc(new Vector2(r.x+18+length,mid),36,mint);
            Text(new Rect(r.xMax,r.y,120,r.height),ms ? Mathf.RoundToInt(value)+" мс" : Mathf.RoundToInt(value*100)+"%",27,mint);
        }
        public static void Panel(bool draw,Vector2 pos=default,bool pressed=false)
        {
            paint=draw; point=pos; hit=pressed;
            if(pressed) drag=-1;
            float s=Osd.Scale;
            Rect safe=Screen.safeArea;
            w=Mathf.Min(1510,safe.width/s-40);
            x=safe.center.x/s-w/2;
            y=(Screen.height-safe.yMax)/s+16;
            h=(safe.height/s-32-308)/7;
            if(paint)
            {
                Osd.Box(new Rect(0,0,Osd.Width,1080),new Color(.01f,.02f,.03f,.91f));
                Osd.Box(new Rect(x,y,w,308+7*h),dark);
                Osd.Box(new Rect(x,y,8,86),mint);
                Text(new Rect(x+32,y,w-64,90),"HX–7   /   НАСТРОЙКИ",36,Osd.White,TextAnchor.MiddleLeft);
            }
            float tw=(w-64)/3;
            for(int i=0;i<3;i++)
                if(Button(new Rect(x+32+tw*i,y+94,tw-6,88),tabs[i],i==tab))tab=i;
            switch(tab)
            {
                case 0:
                    Slide(0,"Чувствительность",ref P.speed,.25f,2.5f);
                    Slide(1,"По вертикали",ref P.vertical,.3f,1.5f);
                    Slide(2,"При прицеливании",ref P.focus,.15f,1);
                    Slide(3,"Сглаживание",ref P.smoothing,0,65,true);
                    Select(4,"Инверсия по вертикали",ref P.invert,toggle);
                    Select(5,"Прицеливание",ref P.holdAim,aim);
                    break;
                case 1:
                    Select(0,"Рука для обзора",ref P.mirror,sides);
                    Select(1,"Джойстик",ref P.fixedStick,stick);
                    Slide(2,"Мёртвая зона",ref P.dead,.02f,.35f);
                    Select(3,"Автобег",ref P.run,toggle);
                    Slide(4,"Размер кнопок",ref P.size,.8f,1.15f);
                    Slide(5,"Видимость кнопок",ref P.opacity,.25f,1);
                    break;
                default:
                    if(Select(0,"Профиль",ref P.quality,qualities))
                    {
                        P.resolution=P.quality==0 ? .68f : P.quality==1 ? .88f : 1;
                        P.aa=P.quality; P.shadows=P.quality==0 ? 0 : 1;
                        P.fps=P.quality==0 ? 0 : 1;
                    }
                    Select(1,"Лимит кадров / с",ref P.fps,frames);
                    Slide(2,"Разрешение",ref P.resolution,.6f,1);
                    Select(3,"Сглаживание MSAA",ref P.aa,samples);
                    Select(4,"Динамические тени",ref P.shadows,toggle);
                    Slide(5,"Эффект объектива",ref P.lens,0,1);
                    Slide(6,"Зерно",ref P.noise,0,1);
                    break;
            }
            float by=y+207+7*h;
            if(Button(new Rect(x+32,by,324,82),"СБРОСИТЬ ВСЁ")) P=new Profile();
            if(Button(new Rect(x+w-370,by,338,82),"СОХРАНИТЬ",true))Save();
        }
    }
}
