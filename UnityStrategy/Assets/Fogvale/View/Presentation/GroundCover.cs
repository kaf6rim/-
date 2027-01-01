using System.Collections.Generic;
using UnityEngine;

namespace Fogvale
{
    // Two crossed faces per plant. World-aligned patches stay continuous across chunks.
    sealed class GroundCover
    {
        readonly List<Vector3> points=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>(),stems=new List<Vector2>();
        readonly List<int> indices=new List<int>();
        byte[] plants,canopy,scorch;
        // Same row-major layout as scene.Roads. Burn comes from this observer's snapshot.
        internal byte[] Crops,Burn;
        internal System.Action<Vector3,int,float> Sample;
        const byte Clear=4,Verge=5;
        public Passage Lots;
        public Engagement Battle;
        public void SetPlants(VoxelWorld world,Landscape scene){
            if(scene==null){plants=canopy=scorch=null;return;}
            plants=new byte[world.Size*world.Size];
            canopy=new byte[plants.Length];
            scorch=scene.Scorch;
            foreach(var p in scene.Objects){
                int k=(p.Z-world.MinXZ)*world.Size+p.X-world.MinXZ;
                if(p.Tree!=null){
                    // Long-lived forest floor. Falling trees never change this field,
                    // so a distant loss cannot give away the position of an enemy.
                    float radius=(p.Model=="pine"?4.8f:5.8f)*p.Scale;
                    int n=Mathf.CeilToInt(radius);
                    for(int z=-n;z<=n;z++)for(int x=-n;x<=n;x++){
                        float shade=1-(x*x+z*z)/(radius*radius);
                        if(shade<=0||!world.Inside(p.X+x,p.Z+z))continue;
                        int i=k+x+z*world.Size;
                        canopy[i]=(byte)Mathf.Min(255,canopy[i]+Mathf.RoundToInt(205*shade));
                    }
                }else if(p.Small){
                    if(plants[k]!=Clear)plants[k]=p.Model switch{"bush"=>1,"reeds"=>2,"tuft"=>3,_=>Clear};
                }else{
                    for(int b=p.Z-3;b<=p.Z+3;b++)for(int a=p.X-3;a<=p.X+3;a++)
                        if(world.Inside(a,b))plants[(b-world.MinXZ)*world.Size+a-world.MinXZ]=Clear;
                }
            }
            // Use the same cross streets as the surface atlas. Keep the lane open
            // and let the unmaintained shoulders support small patches of weeds.
            if(Lots!=null)foreach(var centre in scene.Villages){
                for(int dz=-29;dz<=29;dz++)for(int dx=-29;dx<=29;dx++){
                    int x=centre.I+dx,z=centre.J+dz;
                    if(!world.Inside(x,z))continue;
                    int k=(z-world.MinXZ)*world.Size+x-world.MinXZ;
                    if(plants[k]==Clear)continue;
                    var street=StreetPlan.Pavement(world,centre,dx,dz,scene.Roads[k]);
                    if(street.r>126||street.a!=0)plants[k]=Clear;
                    else if(street.r>21)plants[k]=Verge;
                }
            }
            foreach(var f in scene.Facilities){
                var b=f.Lot;
                for(int j=(int)(b.Z-b.HalfZ)-1;j<=b.Z+b.HalfZ+1;j++)
                for(int i=(int)(b.X-b.HalfX)-1;i<=b.X+b.HalfX+1;i++)
                    if(world.Inside(i,j))plants[(j-world.MinXZ)*world.Size+i-world.MinXZ]=Clear;
            }
        }
        static float Hash(int x,int z,int seed){
            unchecked {
                uint v=(uint)(x*374761393+z*668265263+seed*69069);
                v=(v^(v>>13))*1274126177u;return ((v^(v>>16))&65535)/65536f;
            }
        }
        static float Patch(float x,float z,int seed){
            int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(z);
            float u=Mathf.SmoothStep(0,1,x-i),v=Mathf.SmoothStep(0,1,z-j);
            return Mathf.Lerp(Mathf.Lerp(Hash(i,j,seed),Hash(i+1,j,seed),u),
                Mathf.Lerp(Hash(i,j+1,seed),Hash(i+1,j+1,seed),u),v);
        }
        // One stable succession pattern shared by ground tint and stalk meshes.
        // 0 bare, 1 dry weeds, 2 green weeds, 3 mixed, 4 sparse, 5 standing.
        internal static byte BedCover(int x,int z,int seed,int crop){
            float patch=.54f*Patch(x*.29f,z*.29f,seed+491)+.46f*Patch(x*.53f,z*.53f,seed+813);
            float roll=Hash(x,z,seed+1209);
            if(crop>=3)return (byte)(roll<.18f+patch*(crop==3?.57f:.82f)?patch>.48f?2:1:0);
            float wild=.62f*patch+.38f*roll;
            if(wild>.61f)return 2;
            if(wild>.49f)return 3;
            if(wild<.33f)return 5;
            float gap=Hash(x,z,seed+1212);
            return (byte)(gap<.25f?0:gap<.47f?1:4);
        }
        void AbandonedBed(int x,int z,int y,int seed,int crop,int burn){
            int state=BedCover(x,z,seed,crop);
            if(state==0)return;
            float roll=Hash(x,z,seed+471);
            int stalks=state==5?2:state>=3?1:0;
            for(int j=0;j<stalks;j++){
                float along=(j==0?-.24f:.25f)+(Hash(x,z,seed+21+j)-.5f)*.25f;
                float across=(Hash(x,z,seed+27+j)-.5f)*.24f;
                float vigor=Hash(x,z,seed+32+j);
                var p=new Vector3(x+(crop==1?across:along),y+.035f,z+(crop==1?along:across));
                bool dried=vigor<.57f;
                Plant(p,Meadow.Wheat+(dried?1:0),.53f+.67f*vigor,.52f+.18f*roll,
                    .19f+.93f*roll,burn,Hash(x,z,seed+777+j));
            }
            int weeds=state==1||state==3?1:state==2?(roll>.38f?2:1):0;
            for(int j=0;j<weeds;j++){
                float kind=Hash(x,z,seed+954+j),size=Hash(x,z,seed+967+j);
                float dx=(Hash(x,z,seed+971+j)-.5f)*.84f,dz=(Hash(x,z,seed+981+j)-.5f)*.84f;
                int layer=state==1?5+(int)(kind*2):kind<.09f?12+(int)(kind*54):kind>.90f?11:(int)(kind*5);
                float h=(.32f+.71f*size)*(crop==4?.75f:1);
                Plant(new Vector3(x+dx,y-.008f,z+dz),layer,h,.53f+.51f*size,
                    kind*5,burn,Hash(x,z,seed+994+j));
            }
        }
        void Plant(Vector3 p,int layer,float h,float width,float a,int burn,float survival){
            // A fixed rank per clump keeps damage monotonic across chunk rebuilds.
            if(burn>0){
                if(survival<burn/180f)return;
                if(burn>=90){
                    layer=Meadow.Stubble+(layer&1);
                    h=Mathf.Min(h*.46f,.58f);width*=.77f;
                }else h*=1-burn*.003f;
            }
            if(Sample!=null){Sample(p,layer,h);return;}
            Vector3 u=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(width*.5f);
            var up=Vector3.up*h;
            for(int i=0;i<2;i++){
                int b=points.Count;
                points.Add(p-u);points.Add(p+u);points.Add(p+u+up);points.Add(p-u+up);
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.one);uv.Add(Vector2.up);
                for(int j=0;j<4;j++)stems.Add(new Vector2(j>=2?h:0,layer));
                indices.Add(b);indices.Add(b+1);indices.Add(b+2);indices.Add(b);indices.Add(b+2);indices.Add(b+3);
                u=new Vector3(-u.z,0,u.x);
            }
        }
        public Mesh Build(VoxelWorld w,int id,byte[] roads){
            points.Clear();uv.Clear();stems.Clear();indices.Clear();
            int n=VoxelWorld.ChunkSize,seed=w.LandscapeSeed;
            int x0=w.MinXZ+id%w.Across*n,z0=w.MinXZ+id/w.Across*n;
            for(int z=z0;z<z0+n;z++)for(int x=x0;x<x0+n;x++){
                var c=w.Original(x,z);
                int k=(z-w.MinXZ)*w.Size+x-w.MinXZ;
                int mark=plants?[k]??0,road=roads?[k]??0,burn=Burn?[k]??0,crop=Crops?[k]??0;
                bool rocky=c.Skin==Block.Gravel||c.Skin==Block.Stone;
                bool beach=c.Skin==Block.Sand||c.Skin==Block.Clay;
                if(burn>=180||c.Skin==Block.Path||road>42||mark==Clear||
                   !w.SurfaceIntact(x,z)||w.SolidAt(x,c.Base+.04,z))continue;
                double depth=w.WaterTop(x,z)-c.Base;
                if(depth>1.05)continue;
                if(Lots!=null&&(Battle==null||ReconDisplay.Mode==0&&Battle.Visible(Battle.Active,x,z))&&Lots.Protected(x,z))continue;
                float damage=(scorch?[k]??0)/255f;
                if(crop!=0){
                    if(depth<=.02)AbandonedBed(x,z,c.Base,seed,crop,burn);
                    continue;
                }
                // Derive slope and bank character from immutable neighbours, including
                // across chunk boundaries. The active observation above gates roots.
                int relief=0,stones=0;
                float bank=0;
                bool shore=false;
                void Neighbour(int a,int b){
                    if(!w.Inside(a,b))return;
                    var near=w.Original(a,b);
                    relief+=Mathf.Min(3,Mathf.Abs(c.Base-near.Base));
                    if(near.Skin==Block.Stone||near.Skin==Block.Gravel)stones++;
                    if(near.Water!=Column.Dry)bank=Mathf.Max(bank,1-Mathf.Abs(near.Water-c.Base)*.28f);
                    if(depth>.02&&Mathf.Abs(c.Base-near.Base)<=2&&w.WaterTop(a,b)<=near.Base+.02)shore=true;
                }
                Neighbour(x-1,z);Neighbour(x+1,z);Neighbour(x,z-1);Neighbour(x,z+1);
                if(depth>.02&&!shore)continue;
                if(rocky&&stones==4&&bank==0)continue;
                float slope=Mathf.Clamp01(relief*.18f),high=Mathf.InverseLerp(72,195,c.Base);
                float wood=Mathf.Max(c.Forest/255f,(canopy?[k]??0)/255f);
                if(c.Skin==Block.Podzol)wood=Mathf.Max(wood,.62f);
                float wet=Mathf.Clamp01(c.Humidity/255f+bank*.43f+(c.Skin==Block.Moss?.24f:0));
                float clump=.63f*Patch(x*.0625f,z*.0625f,seed+301)+.37f*Patch(x*.23f,z*.23f,seed+883);
                float rich=Mathf.SmoothStep(0,1,(clump-.32f)*2.15f+(wet-.45f)*.43f);
                float chance=.14f+.75f*rich+.19f*wood+.13f*bank;
                if(c.Skin==Block.CoarseDirt||c.Skin==Block.Dirt)chance*=.64f;
                if(beach)chance*=.12f+bank*.72f;
                if(rocky)chance*=.27f;
                if(mark==Verge)chance=.07f+.61f*rich;
                if(c.Cover!=Cover.None||mark>=1&&mark<=3)chance=1;
                chance=shore?.17f+.73f*rich:chance*(1-.83f*slope)*(1-.32f*high);
                chance*=(1-.96f*damage)*(1-road*.016f);
                if(Hash(x,z,seed+97)>chance)continue;
                float group=Patch(x*.133f,z*.133f,seed+651);
                float dry=Mathf.Clamp01(.61f-wet+.09f*stones+.31f*slope+damage*.49f);
                float species=Hash(x,z,seed+841);
                float edge=1-Mathf.Abs(wood*2-1);
                bool reeds=shore||mark==2||bank>.37f&&species<.28f+.65f*group||
                    wet>.89f&&slope<.36f&&wood<.42f&&group>.72f&&species<.34f;
                bool bush=mark==1||mark!=Verge&&!beach&&group>.48f&&
                    Hash(x,z,seed+453)<.025f+edge*.25f+slope*.15f;
                int count=rich>.6f&&slope<.45f&&!rocky&&mark!=Verge&&Hash(x,z,seed+417)<.48f?2:1;
                for(int j=0;j<count;j++){
                    float h=Hash(x,z,seed+j*19+71),v=Hash(x,z,seed+j*71+43);
                    int tile=h<.18?0:h<.51?1:h<.83?2:h<.93?3:4;
                    float size=(.31f+v*.41f+rich*.23f);
                    if(reeds){tile=Meadow.Reeds+(h>.47f?1:0);size=1.43f+.67f*v+.27f*rich;}
                    else if(bush&&j==0){tile=Meadow.Shrub+(v>.5f?1:0);size=.83f+.53f*h+.26f*edge;}
                    else if(beach){tile=7;size*=.79f+.68f*bank;}
                    else if(rocky||mark==Verge||species<dry*.7f){tile=h<.45f?2:5+(int)(v*2);size*=.77f;}
                    else if(species<wood*(.22f+wet*.61f)||c.Cover==Cover.Fern){tile=8+(int)(v*3);size*=1.19f;}
                    else if(j==0&&wood<.6f&&(group>.65f&&species<.47f||(int)c.Cover>=(int)Cover.Dandelion)){
                        tile=12+(int)(6*Patch(x*.079f,z*.079f,seed+43));
                        if(species<.08f)tile=12+(int)(h*6);
                        size=.55f+.38f*h;
                    }else if(c.Cover==Cover.Tall||rich>.67f&&species>.81f&&wet>.46f){tile=11;size=.92f+.31f*h;}
                    else if(c.Cover==Cover.Short)size*=.72f;
                    size*=1-(reeds?.08f:.29f)*slope-.12f*high-.24f*damage;
                    // Position is independent of species/height, avoiding a visible
                    // diagonal alignment of the shorter stems on each tile.
                    var p=new Vector3(x+(Hash(x,z,seed+61+j)-.5f)*.78f,c.Base-.012f,z+(Hash(x,z,seed+178+j)-.5f)*.78f);
                    float width=reeds?.78f+.32f*h:size*(tile>=Meadow.Shrub?1.39f:.89f+.32f*species);
                    Plant(p,tile,size,width,h*5+v,burn,burn==0?0:Hash(x,z,seed+777+j));
                }
            }
            if(points.Count==0)return null;
            var mesh=new Mesh{name="Meadow clumps"};
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetUVs(1,stems);mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);return mesh;
        }
    }
}
