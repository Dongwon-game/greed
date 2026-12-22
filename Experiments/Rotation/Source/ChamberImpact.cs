using UnityEngine;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        // Damage follows the resolved judgement, independently of the animation
        // last requested by a key. Use the run clock across endless-room rebases.
        const float ImpactDuration=.36f;
        float damageAt,finalImpactAge;
        int damageLost;
        Face ImpactFace;
        string DamageReason;
        float ImpactAge=>clock-damageAt;
        bool DamageNotice=>damageLost>0 && ImpactAge>=0 && ImpactAge<.65f;
        bool ImpactVisible=>hall.ImpactVisible;
        bool LastBlow=>!restored && !passed && run.Hp==0 && damageLost>0;

        // Absolute run time freezes on pause and survives endless chart rebases.
        // The initial flinch is short. Guarding a side lasts until health returns.
        float strainFrom, strainTo, strainAt;
        float Strain => Mathf.SmoothStep(strainFrom,strainTo,
            (clock-strainAt)/(strainTo>strainFrom?.44f:.75f));

        float ReadCondition()
        {
            float missing=Mathf.Clamp01((run.MaxHp-run.Hp)/(float)Mathf.Max(1,run.MaxHp-1));
            float target=missing==0?0:.11f+.89f*missing;
            if(target!=strainTo)
            {
                strainFrom=Strain;
                strainAt=clock;
                strainTo=target;
            }
            return Strain;
        }

        void ResetImpact()
        {
            strainFrom=strainTo=strainAt=0;
            damageLost=0;
            DamageReason=null;
            hall.HideImpact();
        }

        void RecordImpact(Gate gate,string reason,int loss)
        {
            hall.HideImpact();
            damageAt=clock;
            finalImpactAge=0;
            damageLost=loss;
            ImpactFace=gate.Side;
            DamageReason=reason;
        }

        Vector3 Recoil()
        {
            if(!DamageNotice || ImpactAge>=ImpactDuration)return Vector3.zero;
            float age=ImpactAge;
            float pulse=Mathf.SmoothStep(0,1,age/.065f)*(1-Mathf.SmoothStep(0,1,(age-.065f)/.255f));
            float side=ImpactFace==Face.Right?1:ImpactFace==Face.Left?-1:0;
            float pitch=ImpactFace==Face.Ceiling?10:ImpactFace==Face.Floor?-5:3;
            return new Vector3(pitch,side*4,side*6)*pulse;
        }

        void DrawImpact()
        {
            if(page==Page.Result && LastBlow)
            {
                AdvanceFinalImpact(0);
                return;
            }
            if(!Playing || !DamageNotice || ImpactAge>=ImpactDuration){hall.HideImpact();return;}
            hall.Strike(ImpactFace,ImpactAge/ImpactDuration);
        }

        // Finish settles and saves immediately. The menu can show the final
        // impact on the frozen runner without advancing another simulation tick.
        void AdvanceFinalImpact(float delta)
        {
            finalImpactAge+=delta;
            if(finalImpactAge<ImpactDuration)
                hall.Strike(ImpactFace,finalImpactAge/ImpactDuration,true);
            else hall.HideImpact();
        }
    }

    internal sealed partial class Gallery
    {
        Transform impact;
        Vector3 contact;
        Mesh fragments;
        internal bool ImpactVisible=>impact && impact.gameObject.activeSelf;
        internal void HideImpact()
        {
            if(ImpactVisible)impact.gameObject.SetActive(false);
        }

        // Reuse one mesh and the gallery's scratch lists. The contact mark is
        // on the struck side of the moving rig, even after the blade retracts.
        internal void Strike(Face face,float t,bool final=false)
        {
            if(!impact)
            {
                fragments=Bake("Broken sun");
                fragments.MarkDynamic();
                impact=Item("Impact",fragments);
            }
            if(!ImpactVisible)
            {
                impact.gameObject.SetActive(true);
                float side=face==Face.Left?-1:face==Face.Right?1:0;
                var head=runner.HeadPoint;
                var hip=runner.Pelvis;
                Vector3 hit=side!=0?
                    new Vector3(Mathf.Lerp(hip.x,head.x,.42f)+side*.28f,Mathf.Lerp(hip.y,head.y,.42f),0):
                    face==Face.Ceiling?new Vector3(head.x,head.y+.13f,0):new Vector3(hip.x,.45f,0);
                contact=runner.MotionOffset+hit;
                // The route summary covers the lower right of the result.
                if(final)contact.y=Mathf.Max(contact.y,1.01f);
                impact.localRotation=Quaternion.Euler(0,0,90*(int)face);
            }
            // Let the player move out of the strike. Fragments lag behind
            // instead of sticking to the face or following a second dodge.
            float spread=1-(1-t)*(1-t);
            // Sparks from the spike bed rise clear of its retracting front lip.
            float rise=face==Face.Floor?.24f*spread:0;
            impact.localPosition=new Vector3(contact.x,contact.y+rise-.15f*t*t,Distance-.32f-.29f*t);
            float core=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.13f,.52f,t));
            if(core>0)
            {
                // A split ivory star has a deep red keyline on the bright road.
                for(int i=0;i<6;i++)
                {
                    float angle=i*60+14;
                    float length=(i%3==0?.24f:.14f)*core;
                    Slash(angle,0,length,.062f*core,Ember,0);
                    Slash(angle,0,length*.78f,.038f*core,Light,-.004f);
                }
            }
            // A broken crescent opens toward the source of the hit.
            float sweep=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.72f,t));
            if(sweep>0)
            {
                float radius=.085f+.39f*spread;
                for(int i=0;i<18;i++)
                {
                    if(i==5 || i==13)continue;
                    Vector3 Rim(int n,float depth)
                    {
                        float angle=(-170+9*n+spread*8)*Mathf.Deg2Rad;
                        float width=.048f*sweep*Mathf.Sin(n*Mathf.PI/18);
                        return new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0)*(radius-depth*width)+Vector3.forward*.008f;
                    }
                    Quad(Rim(i,0),Rim(i+1,0),Rim(i+1,1),Rim(i,1),Ember);
                    Quad(Rim(i,1),Rim(i+1,1),Rim(i+1,1.42f),Rim(i,1.42f),Hot);
                }
            }
            for(int i=0;i<11;i++)
            {
                float a=360f*i/11+7*(i%3)+9*spread;
                float k=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.76f+.08f*(i%4),t));
                if(k<=0)continue;
                float start=.04f+spread*(.29f+.043f*(i%5));
                float length=(i%3==0?.245f:.135f)*k;
                float width=(i%3==0?.043f:.026f)*k;
                Slash(a,start,length,width,Ember,0);
                Slash(a,start+length*.11f,length*.69f,width*.54f,i%3==0?Light:Hot,-.003f);
            }
            fragments.Clear();
            fragments.SetVertices(vertices);
            fragments.SetColors(colors);
            fragments.SetTriangles(indices,0);
            vertices.Clear();colors.Clear();indices.Clear();
        }

        void Slash(float angle,float start,float length,float halfWidth,Color color,float z)
        {
            float radians=angle*Mathf.Deg2Rad;
            var axis=new Vector3(Mathf.Cos(radians),Mathf.Sin(radians),0);
            var breadth=new Vector3(-axis.y,axis.x,0)*halfWidth;
            var p=axis*start+Vector3.forward*z;
            var corner=p+axis*(length*.29f);
            Quad(p,corner+breadth,p+axis*length,corner-breadth,color);
        }
    }
}
