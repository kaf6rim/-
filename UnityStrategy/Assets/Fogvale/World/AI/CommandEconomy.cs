using System;
using System.Collections.Generic;
using static System.Math;

namespace Fogvale
{
    public sealed partial class TrialCommander
    {
        readonly Dictionary<(int,int),double> avoided=new Dictionary<(int,int),double>();
        readonly Dictionary<Facility,double> searchAfter=new Dictionary<Facility,double>();
        double SearchAfter(Facility key)=>searchAfter.TryGetValue(key,out var value)?value:0;
        readonly List<int> selectedWorkers=new List<int>();
        int location;
        FriendlySite site;
        Project works;
        double mark,progressTime,travelAllowance,nextExpansion;
        bool Busy=>site!=null&&site.Building||works!=null&&!works.Terminal;
        bool Cooling(Place p)=>avoided.TryGetValue((p.I,p.J),out double until)&&until>now;
        void Avoid(Place p,double seconds)=>avoided[(p.I,p.J)]=now+seconds;
        void Maintain(){
            if(site!=null){
                if(!site.Building){
                    if(!site.Live){
                        Avoid(site.At,36);Note("siteInterrupted",site.At);
                        if(site.Kind==Facility.Flak)searchAfter[site.Kind]=now+(airAlarm?30:12);
                    }
                    site=null;
                }else if(site.Remaining<mark){mark=site.Remaining;progressTime=now;travelAllowance=20;}
                else if(now-progressTime>travelAllowance&&orders.Cancel(site)){
                    Avoid(site.At,38);Note("siteStalled",site.At);site=null;Record("cancel site");
                }
            }
            if(works!=null&&!works.Terminal){
                if(works.Worked>mark){mark=works.Worked;progressTime=now;}
                else if((works.ExternalChange||now-progressTime>90)&&orders.Cancel(works.Id))Record("cancel works");
            }
            if(team.QueueCount>0&&team.Training>team.FirstDuration+12&&tier>0&&free>=0){
                // A completed unit has no usable exit. Cancel from the tail
                // through the same refund API until production can resume.
                if(orders.CancelTraining())Record("cancel blocked training");
            }
        }
        bool SaveFor(string item,int cost){
            spending=item+" "+cost;
            return team.Ore<cost&&cost<=team.Capacity;
        }
        bool Train(string key,int step=0,bool save=true){
            var type=TrialRules.Find(key);
            if(!CanTrain(type)&&!(key=="worker"&&team.NeedsRescue))return false;
            if(SaveFor(key,type.Cost))return save;
            if(!orders.Train(type)){Note(orders.Message,home);return false;}
            ordered[step]++;Trains++;Record("train "+key);
            if(key=="aa"||airKnown&&key=="fighter")AirResponses++;
            return true;
        }
        bool Upgrade(Facility kind,bool save=true){
            var p=team.Get(kind);
            if(p==null||p.Busy||p.Level>=TrialRules.MaxLevel||kind!=Facility.Command&&p.Level>=hq)return false;
            int cost=TrialRules.UpgradeCost(p.Spec,p.Level);
            if(cost>team.Capacity)return false;
            if(SaveFor(kind.ToString(),cost))return save;
            if(!orders.Upgrade(p)){Note(orders.Message,p.At);return false;}
            Upgrades++;Record("upgrade "+kind);return true;
        }
        bool Lit(Place p,int half){
            for(int i=-half;i<=half;i++)for(int z=-half;z<=half;z++)
                if(team.At(p.I+i,p.J+z)!=2)return false;
            return true;
        }
        void ClearLot(Place p,int r){
            foreach(var u in team.Units){
                if(!u.Ready||u.Air||u.Job.Assigned||OnCooldown(u)||u.Retreating)continue;
                if(Abs(u.Position.X-p.X)>r+u.Radius+.5||Abs(u.Position.Z-p.Z)>r+u.Radius+.5)continue;
                double theta=(LocalNumber(u)+Decisions)*2.4;
                Send(u,Role.Clear,Point(p.I+Cos(theta)*(r+8),p.J+Sin(theta)*(r+8)));
            }
        }
        bool Construct(Facility kind,Place target,FriendlySite ruin=null,bool save=true){
            if(Busy||labour.Count==0||Cooling(target)||now<SearchAfter(kind))return false;
            var spec=TrialRules.Buildings[kind];
            if(hq<spec.Level)return false;
            int r=spec.Half;
            if(!Lit(target,r)){
                if(ruin!=null||kind==Facility.Extractor)RecruitObserver(target);
                return false;
            }
            if(Dangerous(target,6)){
                if(ruin!=null)Note("unsafeRuin",target);
                Avoid(target,12);return false;
            }
            Grade grade=incomeSites.Count==0||!Have(Facility.Depot)||airAlarm&&kind==Facility.Flak?Grade.Light:Grade.Normal;
            var q=orders.PreviewBuild(kind,target.I,target.J,grade,ruin);
            if(q.Error!=""){
                if(ruin!=null||kind==Facility.Extractor){
                    ClearLot(target,r);Note(q.Error,target);Avoid(target,8);
                }
                return false;
            }
            if(q.Cost>team.Capacity){Note("exceedsStorage",target);Avoid(target,30);return false;}
            if(SaveFor(kind.ToString(),q.Cost))return save;
            // Keep a reserve builder out of the blast radius. Multiple selected
            // workers accelerate construction only after actually reaching it.
            labour.Sort((a,b)=>a.Position.Distance(target).CompareTo(b.Position.Distance(target)));
            int crew=Min(3,Max(1,labour.Count-1));
            if(airAlarm||target.Distance(home)>65)crew=Min(crew,2);
            double distance=0;
            selectedWorkers.Clear();
            foreach(var u in labour){
                if(!q.CanAssign(u.Id))continue;
                selectedWorkers.Add(u.Id);
                distance=Max(distance,u.Position.Distance(target));
                if(selectedWorkers.Count>=crew)break;
            }
            if(selectedWorkers.Count==0)return false;
            if(!orders.Build(kind,target.I,target.J,grade,ruin,selectedWorkers)){
                Note(orders.Message,target);Avoid(target,12);return false;
            }
            site=team.FindSite(p=>p.Building&&p.At.I==target.I&&p.At.J==target.J);
            progressTime=now;mark=site.Remaining;travelAllowance=30+distance*2/Max(1,Roster.worker.Speed);
            if(ruin!=null)Rebuilds++;
            else if(kind==Facility.Extractor){Claims++;nextExpansion=now+85;}
            if(kind==Facility.Flak)AirResponses++;
            Builds++;Record((ruin==null?"build ":"rebuild ")+kind);return true;
        }
        bool Restore(Facility kind,bool save=true){
            if(Busy||labour.Count==0)return false;
            foreach(var p in team.Sites)
                if(p.Established&&p.Hp==0&&p.Kind==kind&&Construct(kind,p.At,p,save))return true;
            return false;
        }
        bool Defend(Facility kind,bool save){
            var spec=TrialRules.Buildings[kind];
            if(hq<spec.Level||Busy||labour.Count==0||now<SearchAfter(kind))return false;
            if(Restore(kind,save))return true;
            if(Count(kind)>=spec.Limit)return false;
            // Search in the lit rear and on both flanks. Failure consumes
            // neither the economy nor another building's retry window.
            double heading=Atan2(objective.Z-home.Z,objective.X-home.X);
            int radius=kind==Facility.Watch?32:kind==Facility.MachineGun?21:14;
            for(int attempt=0;attempt<18;attempt++){
                int n=location++;
                double a=heading+n*2.39996;
                double d=radius+n%5*3;
                var q=Point(home.I+Cos(a)*d,home.J+Sin(a)*d);
                // A destroyed friendly facility still has a rebuildable site.
                // Avoid overlapping it with an emergency defensive position.
                if(team.FindSite(p=>p.Established&&p.Hp==0&&
                    Abs(p.At.I-q.I)<=p.Spec.Half+spec.Half&&
                    Abs(p.At.J-q.J)<=p.Spec.Half+spec.Half)!=null)continue;
                if(Construct(kind,q,null,save))return true;
            }
            searchAfter[kind]=now+8;
            return false;
        }
        bool Expand(bool urgent){
            if(Busy||labour.Count==0||Count(Facility.Extractor)>=TrialRules.Buildings[Facility.Extractor].Limit)return false;
            if(!urgent&&(now<nextExpansion||alarm||now<(Route==Doctrine.Economy||Route==Doctrine.Recon?25:55)))return false;
            foreach(var at in mines){
                if(Owned(at)||Occupied(at)||Cooling(at)||Dangerous(at))continue;
                if(!Lit(at,TrialRules.Buildings[Facility.Extractor].Half))continue;
                var ruin=team.FindSite(p=>p.Kind==Facility.Extractor&&p.Established&&p.Hp==0&&p.At.Distance(at)<1);
                if(Construct(Facility.Extractor,at,ruin,urgent||incomeSites.Count==1))return true;
            }
            if(prospect.HasValue&&(urgent||scouts==0)&&!IsAssigned(Role.Survey,prospect.Value,18))
                RecruitObserver(prospect.Value);
            return false;
        }
        bool DefendAir(){
            if(!airKnown)return false;
            int flak=Count(Facility.Flak);
            bool pending=Queued("aa")||Queued("fighter");
            int cover=antiAir+flak+(pending?1:0);
            if(cover==0&&tier>=3&&team.Population>0){
                if(team.QueueCount>0&&(team.QueueCount>=2||free<TrialRules.Find("aa").Pop)&&
                   !Queued("worker")&&orders.CancelTraining()){
                    Record("clear queue for air defence");return true;
                }
                if(Train("aa"))return true;
            }
            if(hq>=3&&flak==0&&Defend(Facility.Flak,cover==0))return true;
            if(cover==0){
                if(hq<3){
                    if(!Have(Facility.Depot)||incomeSites.Count==0)return false;
                    if(Upgrade(Facility.Command))return true;
                    if(team.Get(Facility.Command).Busy){spending="reserve flak";return true;}
                }
                if(tier>0&&tier<3&&Upgrade(Facility.Arsenal))return true;
                if(free<4&&Upgrade(Facility.Quarters))return true;
            }
            if(airAlarm&&cover<2&&!pending){
                if(tier>=4&&fighters==0&&Train("fighter"))return true;
                if(Train("aa"))return true;
            }
            if(airAlarm&&hq>=4&&Count(Facility.Shield)==0&&cover>0&&Defend(Facility.Shield,false))return true;
            return false;
        }
        void Develop(){
            if(workers==0&&team.Rescue<=0&&(team.NeedsRescue||!Queued("worker"))&&Train("worker"))return;
            // Air cover and repairs reserve real ore before routine replacement
            // orders. Never infer income, roster or site status from an enemy.
            if(DefendAir())return;
            if(incomeSites.Count==0&&(Restore(Facility.Extractor)||Expand(true)))return;
            if(tier==0&&Restore(Facility.Arsenal))return;
            if(team.Population==0&&Restore(Facility.Quarters))return;
            if(!Have(Facility.Depot)&&Restore(Facility.Depot))return;
            if(tier==0||team.Population==0||workers==0||incomeSites.Count==0){
                if(hq>=2&&alarm&&!airAlarm&&Count(Facility.MachineGun)<2)Defend(Facility.MachineGun,false);
                spending="recovery";return;
            }
            if(workers<2&&!Queued("worker")&&Train("worker"))return;
            if(Scouts==0&&scouts==0&&!Queued("scout")&&Train("scout"))return;
            if(Expand(false))return;
            if((alarm&&!airAlarm||attacked&&!airKnown)&&groundGuns<3&&team.QueueCount==0&&Train("rifle"))return;
            if(armorKnown&&tier>=3&&heavy<2&&!Queued("lancer")&&Train("lancer"))return;
            if(armorKnown&&hq>=2&&Count(Facility.Battery)==0&&Defend(Facility.Battery,false))return;
            if(free<4&&Upgrade(Facility.Quarters))return;
            if(hq<TrialRules.MaxLevel&&TrialRules.UpgradeCost(TrialRules.Buildings[Facility.Command],hq)>team.Capacity&&
                Upgrade(Facility.Depot))return;
            if(team.Ore>team.Capacity*.9&&Upgrade(Facility.Depot,false))return;
            if(now>55&&!airAlarm&&Route==Doctrine.Engineering&&Survey())return;
            if(now>36&&Route==Doctrine.Recon&&Count(Facility.Watch)==0&&Defend(Facility.Watch,false))return;
            if(now>95&&Count(Facility.MachineGun)<2&&!alarm&&Defend(Facility.MachineGun,false))return;
            if(now>140&&scouts==0&&!Queued("car")&&!Queued("scout")&&now-lastScout>75&&
                Train(tier>=2?"car":"scout",0,false))return;

            // A spare line of defence remains useful beyond the doctrine's
            // nominal tier. Stockpiling alone never advances a research node.
            bool advance=tier<=plan.BeforeUpgrade.Length;
            if(!advance&&(gunsAtTarget>=2||failedApproaches>=2||free<=1||team.Ore>team.Capacity*.65))
                advance=tier<4&&now>470;
            int quota=tier<=plan.BeforeUpgrade.Length?plan.BeforeUpgrade[tier-1]:4;
            if(advance&&(ordered[tier]>=quota||free<=0)){
                if(hq==tier){
                    if(Upgrade(Facility.Command))return;
                }else{
                    var mine=team.Get(Facility.Extractor);
                    if(mine!=null&&mine.Level<Min(3,hq)&&!mine.Busy&&Upgrade(Facility.Extractor,Route==Doctrine.Economy))return;
                    if(Upgrade(Facility.Arsenal))return;
                }
                if(groundGuns<4&&team.QueueCount==0)Train("rifle",0,false);
                return;
            }
            if(now>440&&tier>=3&&Count(Facility.Flak)==0&&antiAir==0&&!Queued("aa")&&Defend(Facility.Flak,false))return;
            if(!advance&&ordered[tier]>=3&&Upgrade(Facility.Extractor,false))return;
            if(workers<3&&!Queued("worker")&&Train("worker",0,false))return;
            if(gunsAtTarget>=2&&tier>=3&&heavy<2&&!Queued("lancer")&&Train("lancer",tier))return;
            string key=advance?tier==1?"rifle":tier==2?(Route==Doctrine.Recon&&ordered[2]==0?"car":"special"):
                tier==3?"lancer":"fighter":plan.Roster[pattern%plan.Roster.Length];
            if(!advance&&tier>=4&&Route!=Doctrine.Air&&pattern%4==0)key="tank";
            if(TrialRules.Find(key).Pop>free&&free>0)key="rifle";
            int before=Trains;
            Train(key,tier);
            if(!advance&&Trains>before)pattern++;
        }
        // Prefer a crossing or grade break in the lit approach corridor. On
        // accessible maps, shelter the economic target from frontal small arms.
        bool Survey(){
            if(Busy||Projects>=3||now<nextSurvey||workers<2)return false;
            nextSurvey=now+75;
            var intel=team;
            bool along=Abs(objective.X-home.X)>=Abs(objective.Z-home.Z);
            int dx=along?Sign(objective.X-home.X):0,dz=along?0:Sign(objective.Z-home.Z);
            for(int distance=13;distance<home.Distance(objective)*.65;distance+=2){
                var start=Forward(distance,0);
                if(intel.At(start.I,start.J)!=2||intel.Water(start.I,start.J))continue;
                bool wet=false,step=false;
                float y=intel.Surface(start.I,start.J),prev=y;
                for(int i=0;i<13;i++){
                    int x=start.I+dx*i,z=start.J+dz*i;
                    if(intel.At(x,z)!=2||intel.At(x+Abs(dz),z+Abs(dx))!=2)break;
                    float h=intel.Surface(x,z);
                    step|=Abs(h-prev)>1;prev=h;
                    if(intel.Water(x,z)){wet=true;continue;}
                    if(i<4||(!wet&&!step)||Abs(h-y)>.5*i)continue;
                    var request=new ProjectRequest{Kind=wet?ProjectKind.Bridge:ProjectKind.Ramp,Width=2,Thickness=1,
                        Start=new Site(start.I,start.J),End=new Site(x,z),Crew=Min(workers,3)};
                    if(Commission(request))return true;
                    break;
                }
            }
            if(Projects>0)return false;
            var mine=team.Get(Facility.Extractor);
            if(mine==null)return false;
            for(int gap=7;gap<=12;gap++){
                var strip=new Site[5];bool clear=true;
                for(int i=-2;i<=2;i++){
                    int x=mine.At.I+gap*dx+i*Abs(dz),z=mine.At.J+gap*dz+i*Abs(dx);
                    if(intel.At(x,z)!=2||intel.Water(x,z)||
                        Abs(intel.Surface(x,z)-mine.At.Y)>1){clear=false;break;}
                    strip[i+2]=new Site(x,z);
                }
                if(clear&&Commission(new ProjectRequest{Kind=ProjectKind.Fill,Area=strip,Depth=3,Crew=Min(workers,3)}))return true;
            }
            return false;
        }
        bool Commission(ProjectRequest request){
            bool preview=true;
            try{
                var budget=orders.Preview(request);
                if(budget.Reason.Length!=0||budget.Cost>team.Income){
                    orders.Declined(request,budget.Reason.Length!=0?budget.Reason:"exceedsIncome");
                    return false;
                }
                preview=false;
                works=orders.Create(request,budget);
                Projects++;progressTime=now;mark=0;
                Record("works "+request.Kind);return true;
            }catch(ArgumentException error){
                if(preview)orders.Declined(request,error.Message);
                return false;
            } // same geometry checks as the player's preview
        }
    }
}
