using UnityEngine;
namespace Podz
{
    /// <summary>Авторские текстуры кожаного дневника, без сторонних пакетов и материалов на каждый элемент.</summary>
    internal static class MenuStyle
    {
        static readonly System.Collections.Generic.Dictionary<string,Texture2D> loaded=new();
        static Texture2D Get(string name)
        {
            if(!loaded.TryGetValue(name,out var t)||t==null) {t=Resources.Load<Texture2D>("HunterMenu/"+name);loaded[name]=t;}
            return t;
        }
        public static bool Texture(Renderer r,string name)
        {
            if(r==null)return false;var t=Get(name);if(t==null)return false;
            var props=new MaterialPropertyBlock();r.GetPropertyBlock(props);props.SetTexture("_MainTex",t);r.SetPropertyBlock(props);return true;
        }
        public static void Frame(Transform parent,float w,float h,float z)
        {
            var r=Prim.Quad("Обложка дневника",parent,new Vector3(0,0,z),new Vector2(w,h),Color.white);
            Prim.Hud(r); Prim.SetOverlayColor(r,Color.white);
            if(!Texture(r,"BookFrame"))Prim.SetOverlayColor(r,new Color(.07f,.045f,.025f,.98f));
        }
        public static Renderer ShieldIcon(Transform parent,Vector3 position,float size)
        {
            var r=Prim.Quad("Щит бессмертия",parent,position,new Vector2(size,size),Color.white);
            Prim.Hud(r);Prim.SetOverlayColor(r,Color.white);
            Texture(r,"ImmortalityShield");
            return r;
        }
        public static void ShieldTint(Renderer r,bool on) =>
            Prim.SetOverlayColor(r,on?new Color(1f,.79f,.25f):new Color(.58f,.58f,.58f));
        public static bool Title(Transform parent,string name,float y,float w,float h)
        {
            if(Get("Title"+name)==null)return false;
            var r=Prim.Quad("Заголовок "+name,parent,new Vector3(0,y,-.012f),new Vector2(w,h),Color.white);
            Prim.Hud(r);Prim.SetOverlayColor(r,Color.white);Texture(r,"Title"+name);return true;
        }
    }
}