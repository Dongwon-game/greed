using UnityEngine;
using System.Collections.Generic;

namespace GreedLast
{
    internal sealed partial class GreedLastCorridorRunner
    {
        internal Transform BeltKnot=>sashTop;

        // Only remove the seven loose, rigid triangles of the pinned export.
        // Retain the original belt, body weights and the moving top joint.
        internal bool ReleasePennant()
        {
            if(!sashTop)return false;
            var c=mesh.colors32;
            var src=mesh.triangles;
            var keep=new List<int>(src.Length);
            bool Tail(int i)=>c[i].Equals(Violet)||c[i].Equals(VioletShadow);
            for(int k=0;k<src.Length;k+=3)
            {
                if(Tail(src[k]) && Tail(src[k+1]) && Tail(src[k+2]))continue;
                keep.Add(src[k]);keep.Add(src[k+1]);keep.Add(src[k+2]);
            }
            if(src.Length-keep.Count!=21)return false;
            mesh.SetTriangles(keep,0);
            return true;
        }
    }
}

namespace GreedChamber
{
    internal sealed partial class Gallery
    {
        const int Folds=23;
        Mesh silk;
        readonly Vector3[] hem=new Vector3[2*(Folds+1)*4];
        int giltStage=-1;
        readonly Color[] thread=new Color[2*(Folds+1)*4];

        void Sew()
        {
            if(!runner.ReleasePennant())return;
            silk=new Mesh{name="Twin vermilion sashes"};
            silk.MarkDynamic();
            meshes.Add(silk);
            var facets=new List<int>();
            for(int i=0;i<2;i++)
            for(int k=0;k<Folds;k++)
            for(int j=0;j<3;j++)
            {
                int a=(i*(Folds+1)+k)*4+j;
                facets.Add(a);facets.Add(a+4);facets.Add(a+5);
                facets.Add(a);facets.Add(a+5);facets.Add(a+1);
            }
            silk.vertices=hem;
            silk.SetTriangles(facets,0);
            Item(silk.name,silk).SetParent(runner.BeltKnot,false);
        }

        // A travelling wave down two independent tails. The broad stripe
        // catches gold on awakening. Pause and retry use the stride clock.
        void Flow(float phase,int stage)
        {
            if(!silk)return;
            for(int i=0;i<2;i++)
            for(int k=0;k<=Folds;k++)
            {
                float u=k/(float)Folds;
                float bend=u*8.5f-phase*.5f+i*.84f;
                float roll=Mathf.Sin(bend);
                float x=-u*(i==0?.65f:.54f)-u*.031f*Mathf.Cos(bend);
                float y=u*((i==0?-.17f:-.34f)+.107f*roll);
                var p=new Vector3(x,y,-u*(i==0?.66f:.54f)+.044f*u*roll);
                float w=(.031f+.019f*Mathf.Sin(u*3.14f))*(i==0?1:.67f);
                var fold=new Vector3(-.23f,1+.22f*Mathf.Cos(bend),roll*.54f)*w;
                var tip=new Vector3(-.085f,-.022f,-.043f)*Mathf.SmoothStep(0,1,(u-.84f)/.16f);
                int a=(i*(Folds+1)+k)*4;
                hem[a]=p-fold+tip;
                hem[a+1]=p-fold*.66f+tip*.78f;
                hem[a+2]=p-fold*.47f+tip*.62f;
                hem[a+3]=p+fold;
                if(giltStage==stage)continue;
                thread[a]=Hex(0x5d1012);
                thread[a+1]=stage==3?RoyalLeaf:RoyalJasper;
                thread[a+2]=stage==3?Hex(0xdf4e16):Hex(0xe8491d);
                thread[a+3]=i==0?Hot:Ember;
            }
            silk.vertices=hem;
            if(giltStage!=stage){silk.colors=thread;giltStage=stage;}
            silk.RecalculateBounds();
        }
    }
}
