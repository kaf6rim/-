using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public readonly struct Site
    {
        public readonly int X,Z;
        public readonly double Y;
        public Site(int x,int z,double y=double.NaN){X=x; Z=z; Y=y;}
    }
    public sealed class ProjectRequest
    {
        public ProjectKind Kind;
        public Stock Material=Stock.Wood;
        public Grade Grade=Grade.Normal;
        public int Width=4,Thickness=2,Depth=1,Crew=1;
        public Site Start,End;
        public IReadOnlyList<Site> Area;
    }
    public sealed class Operation
    {
        public readonly GridPoint Point;
        public readonly Piece Expected,Value;
        public readonly int Cost;
        public readonly double Work;
        public double Progress {get;internal set;}
        public bool Done {get;internal set;}
        public Operation(GridPoint p,Piece old,Piece value,int cost,double work){
            Point=p; Expected=old; Value=value; Cost=cost; Work=work;
        }
        public Piece Geometry=>Value.Empty?Expected:Value;
        public bool Matches(Operation b)=>Point.Equals(b.Point)&&Cost==b.Cost&&Work==b.Work&&
            Expected.Matches(b.Expected)&&Value.Matches(b.Value);
    }
    public sealed class ProjectPlan
    {
        public readonly ProjectKind Kind;
        public readonly Stock Material;
        public readonly Grade Grade;
        public readonly int Width,Thickness,SupportSpan;
        public readonly IReadOnlyList<Operation> Actions;
        public readonly int Cost,Excavated;
        public readonly double Work;
        public readonly string Warning;
        public bool Reachable {get;internal set;}
        public int Available {get;internal set;}
        public string Reason {get;internal set;}
        internal ProjectPlan(ProjectRequest r,int span,List<Operation> ops,int excavated,string warning){
            Kind=r.Kind; Material=r.Material; Grade=r.Grade; Width=r.Width;
            Thickness=r.Thickness; SupportSpan=span; Actions=ops.AsReadOnly(); Excavated=excavated; Warning=warning;
            foreach(var a in ops){Cost+=a.Cost; Work+=a.Work;}
        }
        public bool Matches(ProjectPlan other){
            if(other==null||Kind!=other.Kind||Material!=other.Material||Grade!=other.Grade||Actions.Count!=other.Actions.Count) return false;
            for(int i=0;i<Actions.Count;i++) if(!Actions[i].Matches(other.Actions[i])) return false;
            return true;
        }
    }

    public static class Engineering
    {
        public const double Tick=.05,Freeboard=.5,DeckThickness=.25,WorkerRate=25,VehicleFactor=2.5;
        public const int InitialOre=3200,Clearance=4,MaxOperations=2400;
        static readonly (double x,double z)[] Samples={(0,0),(-.499,-.499),(-.499,.499),(.499,-.499),(.499,.499)};
        static List<int> Obstructions(VoxelWorld w,int x,int z,double low,double high,bool alongX)
        {
            var rows=new SortedSet<int>();
            for(int y=(int)Floor(Min(low,high))-1;y<Ceiling(Max(low,high)+Clearance);y++) rows.Add(y);
            foreach(var a in w.Shapes(x,z)) rows.Add(a.row);
            var result=new List<int>();
            foreach(int y in rows){
                var b=w.Get(x,y,z); if(b.Empty) continue;
                foreach(var (dx,dz) in Samples){
                    double floor=low+(high-low)*((alongX?dx:dz)+.5);
                    if(b.Top(y,dx,dz)>floor+.0001&&b.Bottom(y,dx,dz)<floor+Clearance-.0001){
                        result.Add(y); break;
                    }
                }
            }
            return result;
        }
        public static bool Dry(VoxelWorld w,Operation a)=>w.Water.DesignLevel(a.Point.X,a.Point.Z)+Freeboard<=Min(a.Value.Low,a.Value.High)+.001;

        static double[] BridgeProfile(VoxelWorld w,int count,int width,Func<int,int,Site> point,double start,double end,out double peak)
        {
            int first=count,last=-1;
            peak=double.NegativeInfinity;
            var edges=new double[count+1];
            for(int k=0;k<=count;k++) edges[k]=start+(end-start)*k/count;
            for(int k=0;k<count;k++) for(int j=0;j<width;j++){
                var p=point(k,j);
                if(!w.Inside(p.X,p.Z)) throw new ArgumentException("桥宽超出地图");
                double floor=w.Top(p.X,p.Z),water=w.Water.DesignLevel(p.X,p.Z);
                edges[k]=Max(edges[k],floor); edges[k+1]=Max(edges[k+1],floor);
                if(double.IsNegativeInfinity(water)) continue;
                first=Min(first,k); last=k; peak=Max(peak,water);
            }
            if(last>=0) for(int k=first;k<=last+1;k++) edges[k]=Max(edges[k],peak+Freeboard);
            for(int k=1;k<=count;k++) edges[k]=Max(edges[k],edges[k-1]-.5);
            for(int k=count-1;k>=0;k--) edges[k]=Max(edges[k],edges[k+1]-.5);
            if(edges[0]>start+.001||edges[count]>end+.001) throw new ArgumentException("桥头空间不足，请延长至两端平坦干岸");
            return edges;
        }

        // Non-battle maps retain the JavaScript migration baseline for replays.
        static (Block tile,int cost,int work,int hp,int span) Legacy(Stock material)=>material switch{
            Stock.Wood=>(Block.Wood,2,45,120,8),
            Stock.Stone=>(Block.Cobble,3,65,240,10),
            Stock.Metal=>(Block.Iron,5,90,400,12),
            _=>throw new ArgumentException("无效材料")
        };
        public static ProjectPlan Plan(VoxelWorld w,ProjectRequest r,bool battle=false)
        {
            var kind=r.Kind;
            if(kind<ProjectKind.Dig||kind>ProjectKind.Road) throw new ArgumentException("未知工程");
            double factor=TrialRules.Strength(r.Grade);
            var m=battle?TrialRules.Material(r.Material):Legacy(r.Material);
            bool deck=kind==ProjectKind.Ramp;
            if(r.Width<2||r.Width>12) throw new ArgumentException("工程宽度为 2–12 格");
            if(deck&&(r.Thickness<1||r.Thickness>3)) throw new ArgumentException("厚度为 1–3 格");
            int span=deck?Max(3,(int)Floor(m.span*factor)):0,hp=Noise.RoundJS(m.hp*factor),cut=0;
            var ops=new List<Operation>();
            var indices=new Dictionary<GridPoint,int>();
            string warning="";
            Piece Build(Shape shape=Shape.Cube,bool axis=true,double low=0,double high=0,double thickness=0,Part part=Part.None)
                =>new Piece(m.tile,false,kind,r.Grade,hp,shape,axis,low,high,thickness,part);
            void Push(int x,int y,int z,Piece value)
            {
                if(!w.Inside(x,z)||y<VoxelWorld.FloorY||y>=w.MaxY-1) throw new ArgumentException("工程超出可编辑范围");
                if(y==VoxelWorld.FloorY&&value.Empty) throw new ArgumentException("不能开凿基岩");
                var old=w.Get(x,y,z);
                if(value.Matches(old)) return;
                double work=kind==ProjectKind.Dig?TrialRules.DigWork:value.Empty?(old.Material==Block.Stone?TrialRules.StoneWork:TrialRules.SoilWork):m.work*factor;
                int cost=kind==ProjectKind.Dig?TrialRules.DigOre:value.Empty?TrialRules.CutOre:TrialRules.PlacedCost(m.cost,r.Grade);
                if(!battle){
                    work=kind==ProjectKind.Dig?100:(value.Empty?(old.Material==Block.Stone?120:70):m.work)*factor;
                    cost=kind==ProjectKind.Dig?1:(int)Ceiling((value.Empty?1:m.cost)*factor);
                }
                var p=new GridPoint(x,y,z);
                var op=new Operation(p,old,value,cost,work);
                if(indices.TryGetValue(p,out int i)) ops[i]=op;
                else {indices.Add(p,ops.Count); ops.Add(op);}
                if(ops.Count>MaxOperations) throw new ArgumentException("工程超过 2400 格，请分段施工");
            }
            double Level(Site p)=>double.IsNaN(p.Y)?w.Top(p.X,p.Z):w.GroundAt(p.X,p.Z,p.Y);
            if(kind==ProjectKind.Dig||kind==ProjectKind.Fill){
                if(r.Depth<1||r.Depth>(kind==ProjectKind.Dig?4:8)) throw new ArgumentException("开挖深度 1–4，填筑层数 1–8");
                if(r.Area==null) throw new ArgumentException("请选择区域");
                foreach(var p in r.Area){
                    int x=p.X,z=p.Z;
                    if(!w.Inside(x,z)) throw new ArgumentException("工程超出地图");
                    if(kind==ProjectKind.Fill){
                        int y=(int)Floor(w.Top(x,z));
                        for(int j=0;j<r.Depth;j++){
                            if(!w.CanFill(x,y+j,z))throw new ArgumentException("填筑范围与已有结构重叠或越界");
                            Push(x,y+j,z,Build());
                        }
                    }else{
                        double h=Level(p);
                        int y=(int)Floor(h-.001);
                        foreach(var a in w.Shapes(x,z)) if(Abs(a.value.Top(a.row)-h)<.001){y=a.row; break;}
                        for(int count=0;y>=VoxelWorld.FloorY&&count<r.Depth;y--){
                            var b=w.Get(x,y,z);
                            if(b.Empty) continue;
                            if(!b.Natural||b.Material==Block.Stone) break;
                            Push(x,y,z,Piece.Air); count++;
                        }
                    }
                }
            }else{
                Site start=r.Start,end=r.End;
                if(!w.Inside(start.X,start.Z)||!w.Inside(end.X,end.Z)) throw new ArgumentException("工程端点超出地图");
                int dx=end.X-start.X,dz=end.Z-start.Z;
                bool axis=Abs(dx)>=Abs(dz);
                int length=Max(Abs(dx),Abs(dz)),dir=Sign(axis?dx:dz);
                if(length<2) throw new ArgumentException("两个端点至少相距 2 格");
                Site Point(int i,int j){
                    int side=j-(r.Width-1)/2;
                    return new Site(start.X+(axis?dir*i:side),start.Z+(axis?side:dir*i));
                }
                end=new Site(axis?end.X:start.X,axis?start.Z:end.Z,end.Y);
                double from=Level(start),to=Level(end),delta=to-from;
                if(Abs(delta)/length>.5) throw new ArgumentException("坡度过陡，长度至少为高差的两倍");
                double[] edges=null;
                if(kind==ProjectKind.Bridge){
                    edges=BridgeProfile(w,length+1,r.Width,Point,from,to,out var peak);
                    if(!double.IsNegativeInfinity(peak)) warning=$"最高水面 {peak:0.00} m，预留 0.5 m";
                }
                if(kind==ProjectKind.Tunnel){
                    foreach(int i in new[]{0,length}){
                        double floor=i==0?from:to,requested=i==0?start.Y:end.Y;
                        if(Abs(floor-requested)>.35) throw new ArgumentException("隧道端点须位于墙外地面");
                        for(int j=0;j<r.Width;j++){
                            var p=Point(i,j);
                            if(!w.Inside(p.X,p.Z)||Obstructions(w,p.X,p.Z,floor,floor,axis).Count!=0)
                                throw new ArgumentException("隧道端点没有完整的外部入口净空");
                        }
                    }
                }
                for(int i=0;i<=length;i++) for(int j=0;j<r.Width;j++){
                    Site p=Point(i,j); int x=p.X,z=p.Z;
                    if(!w.Inside(x,z)) throw new ArgumentException("工程宽度超出地图");
                    if(kind==ProjectKind.Road){
                        // Resurface the existing supporting cell, never manufacture a
                        // crossing, flatten a cliff or confer a movement bonus.
                        int row=(int)Floor(w.Top(x,z)-.001);
                        var surface=w.Get(x,row,z);
                        if(surface.Kind==ProjectKind.Road)continue;
                        if(w.WaterTop(x,z)!=Column.Dry||!surface.Natural||surface.Shape!=Shape.Cube)
                            throw new ArgumentException("道路只可铺在干燥天然地表，水面请用桥梁");
                        if(i>0){
                            var prev=Point(i-1,j);
                            if(Abs(w.Top(prev.X,prev.Z)-w.Top(x,z))>1)
                                throw new ArgumentException("落差过大，请先修坡道");
                        }
                        Push(x,row,z,new Piece(Block.Path,false,kind,r.Grade,hp));
                        continue;
                    }
                    double center=from+delta*i/length,half=delta/length/2;
                    double lo=center-half*dir,hi=center+half*dir;
                    if(edges!=null){
                        lo=edges[dir>0?i:i+1]; hi=edges[dir>0?i+1:i];
                        int y=(int)Floor(Min(lo,hi));
                        if(!w.Get(x,y,z).Empty) throw new ArgumentException("桥面与已有结构重叠");
                        bool flat=Abs(hi-lo)<.00001;
                        Push(x,y,z,Build(flat?Shape.Slab:Shape.Ramp,axis,lo,flat?lo:hi,DeckThickness));
                        continue;
                    }
                    if(w.WaterTop(x,z)!=Column.Dry) warning="邻近水体，开挖可能引水";
                    var blocked=Obstructions(w,x,z,lo,hi,axis);
                    foreach(int row in blocked) Push(x,row,z,Piece.Air);
                    if(kind==ProjectKind.Tunnel){
                        int floor=(int)Floor(Min(lo,hi)); cut+=blocked.Count;
                        if(Abs(hi-lo)>.0001||!w.SolidAt(x,center-.025,z)||blocked.Contains(floor-1))
                            Push(x,floor-1,z,Build(Shape.Ramp,axis,lo,hi));
                        continue;
                    }
                    int anchor=(int)Floor(Min(lo,hi)-.001);
                    if((i==0||i==length||i%span==0)&&(j==0||j==r.Width-1)){
                        double foot=VoxelWorld.FloorY;
                        foreach(double h in w.Surfaces(x,z)) if(h<=Min(lo,hi)-r.Thickness+.001) foot=h;
                        for(int y=(int)Floor(foot);y<anchor-r.Thickness+1;y++)
                            if(w.Get(x,y,z).Empty) Push(x,y,z,Build(part:Part.Support));
                    }
                    for(int layer=0;layer<r.Thickness;layer++)
                        Push(x,anchor-layer,z,Build(Shape.Ramp,axis,lo-layer,hi-layer,1,Part.Deck));
                }
            }
            if(kind==ProjectKind.Tunnel&&cut==0) throw new ArgumentException("通道无实体需要清理");
            if(ops.Count==0) throw new ArgumentException("无需施工，请避开岩层和人工表面");
            return new ProjectPlan(r,span,ops,cut,warning);
        }
    }
}
