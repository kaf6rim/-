using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Fogvale
{
    // The load-bearing surfaces stay in SurfaceMesh / ChunkMesher. This batch
    // contains only fittings attached to surviving, observed pieces of a sector.
    internal sealed partial class FortMesh
    {
        internal Mesh Infrastructure(VoxelWorld map,int id)
        {
            if(!map.Edited(id))return null;
            int size=VoxelWorld.ChunkSize;
            int x0=map.MinXZ+id%map.Across*size,z0=map.MinXZ+id/map.Across*size;
            for(int z=z0;z<z0+size;z++)for(int x=x0;x<x0+size;x++){
                if(!map.HasEdits(x,z))continue;
                // Extent deliberately trims non-cubes above the ground. Walk
                // elevated decks separately, including unsupported sections.
                foreach(var (row,b) in map.Shapes(x,z)){
                    if(b.Kind==ProjectKind.Bridge||b.Kind==ProjectKind.Ramp)
                        Span(map,new GridPoint(x,row,z),b);
                    else if(b.Kind==ProjectKind.Tunnel&&b.Shape==Shape.Ramp)
                        Bore(map,x,z,CeilToInt(Max((float)b.Low,(float)b.High)),b.AlongX);
                }
                map.Extent(x,z,out int first,out int last);
                int bed=map.Original(x,z).Base;
                for(int y=first;y<last;y++){
                    var b=map.Get(x,y,z);
                    if(b.Role==Part.Support)Pier(x,y,z);
                    else if(b.Empty&&y+clearance<bed&&Bored(map,x,z,y)){
                        // Horizontal tunnelling leaves the natural floor intact
                        // and has no deck operation. Accept only a cut arcade.
                        Bore(map,x,z,y,true);
                        Bore(map,x,z,y,false);
                    }
                }
            }
            if(p.Count==0)return null;
            var mesh=new Mesh{name="Engineering",indexFormat=p.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            p.Clear();n.Clear();colors.Clear();uv.Clear();indices.Clear();
            return mesh;
        }

        // The local frame follows the two actual deck edges. Using a shear
        // instead of rotating a box keeps neighbouring end plates coincident.
        void Girder(Vector3 c,Vector3 run,Vector3 across,float height,int colour){
            var up=Vector3.up*height;
            Face(c+up*.5f,across,run,colour);Face(c-up*.5f,run,across,colour);
            Face(c+across*.5f,run,up,colour);Face(c-across*.5f,up,run,colour);
            Face(c+run*.5f,up,across,colour);Face(c-run*.5f,across,up,colour);
        }
        void Pier(int x,int y,int z){
            // Collars wrap real support voxels, never invent a solid embankment.
            B(x,y+.03f,z,1.09f,.13f,1.09f,coal);
            B(x,y+.16f,z,1.035f,.065f,1.035f,(y&3)==0?yellow:edge);
            for(int k=-1;k<=1;k+=2)for(int j=-1;j<=1;j+=2)
                B(x+k*.475f,y+.21f,z+j*.475f,.12f,.83f,.12f,steel);
        }
        void Span(VoxelWorld map,GridPoint cell,Piece deck){
            bool bridge=deck.Kind==ProjectKind.Bridge;
            int x=cell.X,z=cell.Z,row=cell.Y;
            var above=map.Get(x,row+1,z);
            bool top=above.Kind!=deck.Kind||above.Shape==Shape.Cube||
                System.Math.Abs(above.Bottom(row+1)-deck.Top(row))>.001;
            var at=P(x,(float)deck.Top(row),z);
            var up=Vector3.up;
            var run=(deck.AlongX?Vector3.right:Vector3.forward)+up*(float)(deck.High-deck.Low);
            var side=Vector3.Cross(run,up);
            int station=deck.AlongX?x:z;
            int skin=deck.Material==Fogvale.Block.Wood?olive:deck.Material==Fogvale.Block.Cobble?sage:steel;
            if(top){
                // Flush transverse expansion joints; the base stock still reads.
                Face(at+up*.016f-run*.41f,side*.99f,run*.083f,coal);
                if(!bridge)Face(at+up*.016f+run*.1f,side*.95f,run*.074f,edge);
            }
            for(int sign=-1;sign<=1;sign+=2){
                var outward=side*sign;
                int dx=(int)outward.x,dz=(int)outward.z;
                var other=map.Get(x+dx,row,z+dz);
                if(other.Kind==deck.Kind&&other.Shape!=Shape.Cube&&other.AlongX==deck.AlongX&&
                    System.Math.Abs(other.Top(row)-deck.Top(row))<.001)continue;
                var edgeAt=at+outward*.47f;
                Girder(edgeAt-up*.12f,run,side*.19f,.20f,coal);
                if(!bridge){
                    // The side truss lies against a one-metre ramp skin. Its
                    // bottom chord stops at the underside of this layer.
                    Girder(edgeAt-up*.90f,run,side*.18f,.15f,steel);
                    float rise=(station&1)==0?.64f:-.64f;
                    Girder(edgeAt-up*.54f+outward*.06f,run+up*rise,side*.10f,.16f,skin);
                    Girder(edgeAt-up*.49f-run*.43f,run*.115f,side*.15f,.91f,edge);
                }
                if(!top)continue;
                Face(at+outward*.255f+up*.025f,side*.108f,run*.91f,(station&3)==0?ivory:yellow);
                int cap=(station&3)==0?yellow:skin;
                Girder(edgeAt+up*.10f,run*.96f,side*.21f,.21f,cap);
                if(!bridge){
                    if((station&3)==0)Girder(edgeAt+up*.234f,run*.40f,side*.14f,.056f,cyan);
                    continue;
                }
                // A modular Warren parapet on both field and permanent bridges.
                Girder(edgeAt+up*.75f,run,side*.13f,.115f,steel);
                Girder(edgeAt+up*.45f,run+up*((station&1)==0?.52f:-.52f),side*.11f,.13f,skin);
                if((station&1)==0){
                    Girder(edgeAt+up*.49f-run*.425f,run*.135f,side*.16f,.66f,coal);
                    Girder(edgeAt+up*.83f-run*.425f,run*.15f,side*.17f,.09f,cyan);
                }
                if(deck.Role==Part.Deck&&map.CableEdges.TryGetValue(cell,out var cable)&&
                    cable.length>0&&cable.side==dx+dz)
                    Suspension(edgeAt,run,side,sign,cable.length,cable.offset);
            }
        }
        void Suspension(Vector3 at,Vector3 run,Vector3 side,int sign,int length,int offset){
            var up=Vector3.up;
            float Height(float t){
                float u=2*(offset+t)/length-1;
                return 1.13f+Min(5.6f,length*.12f)*u*u;
            }
            float a=Height(-.5f),b=Height(.5f);
            Girder(at+up*((a+b)*.5f),run+up*(b-a),side*.145f,.15f,coal);
            float h=Height(0);
            if(offset==0||offset==length){
                Girder(at+up*(h*.5f),run*.50f,side*.43f,h+.46f,olive);
                Girder(at+up*.47f,run*.78f,side*.66f,1.09f,coal);
                Girder(at+up*.95f,run*.72f,side*.61f,.24f,yellow);
                // Paired guide rails and a keeper shoe on the outer tower face.
                var outer=at+side*(sign*.232f);
                for(int k=-1;k<=1;k+=2)
                    Girder(outer+run*(k*.175f)+up*(h*.5f),run*.067f,side*.079f,h,steel);
                for(float y=1.75f;y<h-.42f;y+=1.2f)
                    Girder(outer+up*y,run*.48f,side*.126f,.112f,edge);
                Girder(at+up*h,run*.64f,side*.54f,.29f,steel);
                Girder(outer+up*h+side*(sign*.056f),run*.25f,side*.114f,.218f,yellow);
                Girder(at+up*(h+.26f),run*.39f,side*.29f,.15f,cyan);
            }else if(offset%3==0){
                Girder(at+up*(h*.5f),run*.09f,side*.085f,h,edge);
                Girder(at+up*h,run*.23f,side*.21f,.21f,yellow);
            }
        }

        const int clearance=Engineering.Clearance;
        static bool Bored(VoxelWorld w,int x,int z,int y){
            return w.HasEdits(x,z)&&w.SolidAt(x,y-.06,z)&&w.SolidAt(x,y+clearance+.06,z)&&
                !w.Obstructed(x,z,0,0,y+.01,y+clearance-.01);
        }
        void Bore(VoxelWorld w,int x,int z,int y,bool alongX){
            int u=alongX?1:0,v=1-u;
            int roof=y+clearance;
            if(!w.SolidAt(x,roof+.06,z)||w.SolidAt(x,roof-.06,z))return;
            // A portal needs an exposed headwall, a clear approach, another
            // covered row behind it, and a lane next to this one. Avoid writing
            // job state or surveying the hidden world to locate either portal.
            bool Cut(int a,int b){
                int i=x+a*u-b*v,j=z+a*v+b*u;
                if(!w.HasEdits(i,j))return false;
                if(Bored(w,i,j,y))return true;
                for(int row=y-3;row<=y;row++){
                    var f=w.Get(i,row,j);
                    if(f.Kind==ProjectKind.Tunnel&&f.AlongX==alongX&&f.Shape==Shape.Ramp&&
                       System.Math.Abs(f.Top(row)-y)<=1.5&&w.SolidAt(i,roof+1.06,j))return true;
                }
                return false;
            }
            bool left=Cut(0,-1),right=Cut(0,1);
            if(!left&&!right)return;
            var run=P(u,0,v);var side=P(-v,0,u);var up=Vector3.up;
            var head=P(x,roof,z);
            for(int sign=-1;sign<=1;sign+=2){
                int i=x+sign*u,j=z+sign*v;
                if(!w.Inside(i,j)||w.Obstructed(i,j,0,0,y+.59,roof+.71)||Cut(sign,0)||!Cut(-sign,0))continue;
                var outwards=run*sign;
                var face=head+outwards*.66f;
                // The beam lies above the true aperture, with chamfered,
                // high-contrast chevrons and a recessed navigation light.
                Girder(face+up*.38f,run*.48f,side,.75f,coal);
                Girder(face+up*.5f+outwards*.10f,run*.51f,side*.96f,.43f,olive);
                Girder(face+up*.81f,run*.62f,side,.125f,edge);
                Girder(face+up*.145f+outwards*.26f,run*.054f,side*.56f,.105f,cyan);
                for(int k=-1;k<=1;k+=2){
                    Girder(face+up*.5f+outwards*.368f+side*(k*.23f),run*.035f,side*.195f+up*.34f,.16f,yellow);
                    if(k<0?left:right)continue;
                    int sx=x-k*v,sz=z+k*u;
                    if(!w.SolidAt(sx,y+1.4,sz)||!w.SolidAt(sx,roof-.12,sz))continue;
                    // Buttresses sit outside the opening, flush against rock.
                    var outer=face+side*(k*.83f);
                    Girder(outer-up*1.54f,run*.61f,side*.63f,4.56f,steel);
                    Girder(outer-up*1.62f+outwards*.27f,run*.29f,side*.42f,3.3f,olive);
                    Girder(outer-up*3.49f,run*.87f,side*.66f,.98f,coal);
                    Girder(outer-up*2.99f,run*.87f,side*.66f,.19f,yellow);
                    Girder(outer+up*.4f,run*.82f,side*.66f,.93f,coal);
                    Girder(outer+up*.44f+outwards*.4f,run*.094f,side*.36f,.22f,cyan);
                    // A service conduit, louvred controller and armoured
                    // footplate fit wholly outside the excavation envelope.
                    var panel=outer+outwards*.455f;
                    Girder(panel+side*(k*.22f)-up*1.48f,run*.093f,side*.087f,2.99f,steel);
                    Girder(panel-up*.78f,run*.123f,side*.35f,.95f,coal);
                    for(int fin=0;fin<4;fin++)
                        Girder(panel+outwards*.074f-up*(.46f+fin*.138f),run*.041f,side*.268f,.052f,edge);
                    Girder(panel+outwards*.07f-up*1.109f,run*.04f,side*.22f,.071f,yellow);
                    Girder(panel-up*2.21f,run*.13f,side*.344f,.54f,steel);
                    Girder(panel+outwards*.071f-up*2.16f,run*.039f,side*.141f,.077f,cyan);
                    for(int bolt=-1;bolt<=1;bolt+=2)
                        Girder(panel+side*(bolt*.187f)-up*3.54f,run*.096f,side*.089f,.134f,edge);
                }
            }
        }
    }
}
