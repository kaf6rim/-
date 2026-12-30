using System;
using System.IO;
using System.Globalization;
namespace Fogvale.Testing
{
    // Explicit acceptance-test sequence. No opposing state, preplaced assets,
    // free ore or ability to bypass the normal command checks.
    public static class FieldOrders
    {
        public static void Act(Army a,int step){
            var b=a.Battle;var f=b.Current;
            if(step==0){
                if(!b.Train(TrialRules.Find("scout")))throw new Exception(b.Message);
                if(!b.Upgrade(f.Get(Facility.Command)))throw new Exception(b.Message);
                var home=f.Get(Facility.Command).At;
                for(int d=9;d<=22;d++)for(int j=-8;j<=8;j++){
                    int x=home.I+d,z=home.J+j;
                    if(!b.Visible(0,x,z)||!b.Visible(0,x,z+1))continue;
                    var q=new ProjectRequest{Kind=ProjectKind.Fill,Area=new[]{new Site(x,z),new Site(x,z+1)},Depth=2,Crew=2};
                    try{
                        var plan=a.Works.Preview(q);
                        if(plan.Reason.Length==0){a.Works.Create(q,plan);return;}
                    }catch(ArgumentException){}
                }
                throw new Exception("No legal site");
            }
            if(step==380){
                var scout=a.Units.Find(u=>u.Side==0&&u.Spec.Key=="scout");
                var marker=a.World.Camps.Front.House;
                if(scout==null||a.MoveGroup(new[]{scout},new Place(marker.X,scout.Position.Y,marker.Z))!=1)throw new Exception("scout");
            }
            if(step==960){
                b.Upgrade(f.Get(Facility.Extractor));
                var home=f.Get(Facility.Command).At;
                for(int d=12;d<=22;d++)for(int j=-10;j<=10;j++)
                    if(b.Build(Facility.Watch,home.I-d,home.J+j,Grade.Normal))return;
                throw new Exception("No tower site");
            }
            if(step==2050)b.Upgrade(f.Get(Facility.Arsenal));
            if(step==3200||step==6500)b.Train(TrialRules.Find("special"));
            if(step==12000&&!b.Train(TrialRules.Find("aa")))throw new Exception(b.Message);
            if(step==7500)b.Upgrade(f.Get(Facility.Command));
            if(step==9300)b.Upgrade(f.Get(Facility.Arsenal));
            if(step==11000)b.Upgrade(f.Get(Facility.Quarters));
            if(step==14000||step==17000||step==20200||step==22600)b.Train(TrialRules.Find("lancer"));
            if(step==15000||step==19000||step==21000)b.Train(TrialRules.Find("apc"));
            if(step==8000||step==16000||step==20000||step==22000){
                var hq=f.Get(Facility.Command).At;
                a.MoveGroup(a.Units.FindAll(u=>u.Ready&&u.Side==0&&u.Spec.Key!="worker"&&u.Spec.Key!="scout"&&u.Spec.Key!="aa"),new Place(hq.X+5,hq.Y,hq.Z-12));
            }
        }
        public static void Probe(Army a,int step,TextWriter output){
            void Save(int id,Place pos,double heading,int hp){
                output.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2:G17},{3:G17},{4:G17},{5:G17},{6}",step,id,pos.X,pos.Y,pos.Z,heading,hp));
            }
            foreach(var u in a.Units)Save(u.Id,u.Position,u.Heading,u.Hp);
            foreach(var p in a.Battle.Posts)Save(-p.Id,p.At,p.Site.Turns*Math.PI/2,p.Hp);
        }
    }
}
