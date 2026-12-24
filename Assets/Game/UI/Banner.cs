using System.Collections.Generic;
using UnityEngine;
namespace Podz
{
    /// <summary>Компактные сообщения в левом нижнем углу. Одна очередь, короткое время, без перекрытия центра/HP.</summary>
    public class Banner : MonoBehaviour
    {
        public static Banner I;
        public static string LastTitle="", LastText="";
        public static bool LastGood;
        public static int ShownGood,ShownBad;
        public const float Duration=2f;
        struct Notice { public bool Good; public string Title,Sub,Reason; public float Created; }
        readonly Queue<Notice> _pending=new Queue<Notice>();
        Transform _root; Renderer _bg, _textRenderer; TextMesh _text; float _until;
        Vector2 _extent;
        Rect _area;
        public static bool Visible => I != null && I._root != null && I._root.gameObject.activeSelf;
        public static Rect Area => !Visible || HudPanel.ModalOpen ? Rect.zero : I._area;
        static readonly string[] _names={"Слайм","Ходячий гриб","Мандрагора","Василиск","Живые доспехи","Мимик","Красный дракон"};
        public static void Captured(MonsterKind k,ItemId loot,int count)
        {
            ShownGood++; Show(true,_names[(int)k]+": добыча",Items.Name(loot)+": "+count+" шт. На земле","");
            Sfx.Play(SfxId.Success,null,.45f);
        }
        public static void Ruined(MonsterKind k,string why)
        {
            ShownBad++;Show(false,_names[(int)k]+": добыча испорчена","",HintsToggle.On?why:"");Sfx.Play(SfxId.Fail,null,.4f);
        }
        public static void Show(bool good,string title,string sub,string reason)
        {
            LastGood=good;LastTitle=title;LastText=sub+(string.IsNullOrEmpty(reason)?"":" | "+reason);
            Debug.Log("[Banner] "+title+" "+LastText);
            if(I != null) I.Enqueue(new Notice {Good=good,Title=title,Sub=sub,Reason=reason});
        }
        public void AttachTo(Transform cam)
        {
            I=this;transform.SetParent(cam,false);transform.localPosition=new Vector3(0,0,HudPanel.Z);
            _root=new GameObject("CornerNotice").transform;_root.SetParent(transform,false);
            _bg=Prim.Hud(Prim.Quad("NoticeBg",_root,new Vector3(0,0,.004f),new Vector2(.92f,.16f),new Color(.05f,.05f,.04f,1f)));
            _bg.sortingOrder=20;
            Prim.SetOverlayColor(_bg, HudPanel.HudTint);
            _text=Prim.Text(_root,new Vector3(-.43f,.055f,0),"",.032f,Color.white,TextAnchor.UpperLeft);
            _textRenderer=_text.GetComponent<MeshRenderer>();_textRenderer.sortingOrder=21;
            _root.gameObject.SetActive(false);
        }
        void Enqueue(Notice n)
        {
            if(_pending.Count>=4)_pending.Dequeue();
            n.Created=Time.unscaledTime;
            _pending.Enqueue(n);if(!Visible)Next();
        }
        void Next()
        {
            if(_pending.Count==0){_root.gameObject.SetActive(false);return;}
            while(_pending.Count>0 && Time.unscaledTime-_pending.Peek().Created>4f)_pending.Dequeue();
            if(_pending.Count==0){_root.gameObject.SetActive(false);return;}
            var n=_pending.Dequeue();
            string message=n.Title+(string.IsNullOrEmpty(n.Sub)?"":"\n"+n.Sub);
            // Обоснование порчи хранится в бестиарии/добровольной помощи, не заполняет угол длинными инструкциями.
            _text.text=message;_text.color=n.Good?new Color(.65f,1f,.7f):new Color(1f,.65f,.55f);
            _until=Time.unscaledTime+Duration;_root.gameObject.SetActive(true);
            Layout(HudBottom.Extent);
        }
        void Layout(Vector2 extent)
        {
            _extent = extent;
            var size = HudBottom.Fit(_text, extent, .77f, ControlHints.XR ? .032f : .030f);
            float x = -extent.x + HudPanel.Margin;
            float y = HudBottom.Y(extent, HudBottom.NoticeInset);
            transform.localPosition = new Vector3(x + size.x * .5f, y, HudPanel.Z);
            _bg.transform.localScale = new Vector3(size.x, size.y, 1f);
            _text.transform.localPosition = new Vector3(-size.x * .5f + .014f, size.y * .5f - .012f, 0);
            _area = new Rect(x, y + size.y * .5f, size.x, size.y);
        }
        void Update()
        {
            if (!Visible) return;
            if (Time.unscaledTime >= _until) Next();
            if (!Visible) return;
            var extent = HudBottom.Extent;
            if (_extent != extent) Layout(extent);
            _bg.enabled = _textRenderer.enabled = !HudPanel.ModalOpen;
        }
        public static void DebugHold(){if(I!=null)I._until=Time.unscaledTime+Duration;}
        void OnDestroy(){if(I==this)I=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void Reset(){I=null;LastTitle=LastText="";ShownGood=ShownBad=0;}
    }
}
