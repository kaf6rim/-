using static System.Math;
namespace Fogvale
{
    public sealed partial class Movement
    {
        public double AirFloor(double x,double z){
            int i=Place.Cell(x),j=Place.Cell(z);
            double h=Max(World.Top(i,j),World.WaterTop(i,j));
            return Map.Roof(x,z,h);
        }
        public Place Orbit(Unit u,Place p){
            double room=Max(0,World.MaxXZ-2*(u.Spec.Speed/u.Spec.Turn+3)-3);
            return new Place(Limit(p.X,room),0,Limit(p.Z,room));
        }
        // flight.js tangent tracking with wing-wide lookahead. No attack orders here.
        public void Fly(Unit u,double dt){
            var p=u.Position;var s=u.Spec;
            double old=u.Heading,r=s.Speed/s.Turn+3;
            u.Target??=Orbit(u,new Place(p.X-r*Cos(old),0,p.Z+r*Sin(old)));
            var goal=u.Target.Value;
            double Bearing(double x,double z)=>Atan2(x,z)+Atan2(r,Sqrt(x*x+z*z)-r);
            double dx=goal.X-p.X,dz=goal.Z-p.Z,step=s.Speed*dt*(u.Retreating?TrialRules.RetreatSpeed:1);
            double desired=Bearing(dx,dz),ahead=Bearing(dx-step*Sin(old),dz-step*Cos(old));
            double turn=Limit((p.Distance(goal)>r*.4?Angle(ahead-desired)/dt:0)+Angle(desired-old)*3.2,s.Turn);
            u.YawRate+=Limit(turn-u.YawRate,4.2*dt);
            u.Heading=old+u.YawRate*dt;
            double mid=old+u.YawRate*dt*.5;
            double x=p.X+Sin(mid)*step,z=p.Z+Cos(mid)*step;
            double Wing(double a,double b,double h){
                double peak=VoxelWorld.FloorY;
                for(double k=-s.Width/2;k<=s.Width/2;k++)peak=Max(peak,AirFloor(a+Cos(h)*k,b-Sin(h)*k));
                return peak;
            }
            double ground=AirFloor(x,z),minimum=Max(ground+10,Wing(x,z,u.Heading)+6);
            for(int i=1;i<=12;i++){
                double t=i*.18,h=u.Heading+u.YawRate*t/2;
                ground=Max(ground,Wing(x+Sin(h)*s.Speed*t,z+Cos(h)*s.Speed*t,u.Heading+u.YawRate*t)-t*2);
            }
            double climb=Max(-4,Min(6,(ground+s.Altitude-p.Y)*1.6));
            u.Vertical+=Limit(climb-u.Vertical,7*dt);
            u.Position=new Place(x,Max(minimum,p.Y+u.Vertical*dt),z);
            u.Bank+=(Limit(-u.YawRate*.35,.51)-u.Bank)*(1-Exp(-5*dt));
            u.Pitch=-Atan2(u.Vertical,s.Speed);
            u.Speed=s.Speed;u.Travel+=step;u.State=Activity.Patrol;
        }
    }
}
