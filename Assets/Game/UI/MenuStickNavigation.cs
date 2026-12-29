using System;
using UnityEngine;
namespace Podz
{
    /// <summary>Навигация по видимым кнопкам. Гистерезис и задержка автоповтора исключают дребезг.</summary>
    internal sealed class MenuStickNavigation
    {
        public int Focus {get;private set;}=-1;
        public bool UsingStick {get;private set;}
        readonly bool[] armed=new bool[2];
        int owner=-1;
        Vector2Int held;
        float repeatAt;
        public void Reset(int initial){Focus=initial;UsingStick=false;owner=-1;Array.Clear(armed,0,2);held=Vector2Int.zero;repeatAt=0;}
        public bool Ensure(int count,Func<int,bool> eligible)
        {
            if(Focus>=0&&Focus<count&&eligible(Focus))return false;
            Focus=-1;for(int i=0;i<count;i++)if(eligible(i)){Focus=i;break;}return true;
        }
        public void Use()=>UsingStick=true;
        public bool Tick(Vector2 input,int count,Func<int,bool> eligible,Func<int,Vector2> center)
            =>TickPair(Vector2.zero,false,input,true,count,eligible,center);
        public bool TickPair(Vector2 left,bool lt,Vector2 right,bool rt,int count,Func<int,bool> eligible,Func<int,Vector2> center)
        {
            bool adjusted=Ensure(count,eligible);
            for(int i=0;i<2;i++)
            {
                bool tracked=i==0?lt:rt;var axis=i==0?left:right;
                if(!tracked)armed[i]=false;
                else if(axis.magnitude<.30f)armed[i]=true;
            }
            if(owner>=0)
            {
                bool tracked=owner==0?lt:rt;var axis=owner==0?left:right;
                if(!tracked||axis.magnitude<.30f){owner=-1;held=Vector2Int.zero;}
                else {var other=owner==0?right:left;if(other.magnitude>=.65f)armed[1-owner]=false;}
            }
            if(owner<0)
            {
                if(lt&&armed[0]&&left.magnitude>=.65f)owner=0;
                else if(rt&&armed[1]&&right.magnitude>=.65f)owner=1;
                if(owner<0)return adjusted;
                armed[owner]=false;
                var other=owner==0?right:left;if(other.magnitude>=.65f)armed[1-owner]=false;
            }
            Vector2 input=owner==0?left:right;
            if(input.magnitude<.65f||Focus<0)return adjusted;
            Vector2Int dir=Mathf.Abs(input.x)>Mathf.Abs(input.y)?new Vector2Int(input.x>0?1:-1,0):new Vector2Int(0,input.y>0?1:-1);
            bool first=dir!=held;
            if(!first&&Time.unscaledTime<repeatAt)return adjusted;
            held=dir;repeatAt=Time.unscaledTime+(first ? .38f : .18f);
            UsingStick=true;
            Vector2 from=center(Focus);float best=float.PositiveInfinity;int index=Focus;
            for(int i=0;i<count;i++)
            {
                if(i==Focus||!eligible(i))continue;
                Vector2 delta=center(i)-from;
                float along=Vector2.Dot(delta,(Vector2)dir);
                if(along<.018f)continue;
                float cross=Mathf.Abs(dir.x!=0?delta.y:delta.x);
                float score=along+cross*4.5f;
                if(score<best){best=score;index=i;}
            }
            Focus=index;return true;
        }
    }
}