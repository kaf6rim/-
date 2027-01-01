"""Compare independent generated maps. Values are estimates, never actual player income."""
import csv, statistics as st, math, sys
from pathlib import Path

def load(folder,key):
    with (folder/(key+'.csv')).open(encoding='utf-8-sig') as f:
        return [{k:(v if k=='terrain' else float(v)) for k,v in r.items()} for r in csv.DictReader(f)]

def evaluate(root):
    sites=load(root,'sites')
    ore=load(root,'ore')
    edges=load(root,'links')
    rings=load(root,'rings')
    profiles=[]
    for site in sites:
        m,side=site['id'],site['side']
        group=[r for r in ore if r['id']==m]
        choices=[r for r in group if r['side']==side]
        protected=next(r for r in choices if r['mine']==side)
        if protected['route']<0:
            raise ValueError(f"Unresolved protected path {root}, {m} {side}")
        row={k:site[k] for k in ('id','side','terrain','seed','midTpi','midBarrier','intel','flatLots','workerExits','tankExits','roadNeck')}
        row['travel']=protected['seconds']
        row['fill']=protected['fill']
        close=math.hypot(site['hqx']-protected['x'],site['hqz']-protected['z'])<=65
        row['aiCrew']=3 if close else 2
        for crew in (1,2,3):
            def arrival(a):
                return a['seconds']+(26+2.4*a['fill'])/crew
            def pay(a):
                return arrival(a)+(185+3*a['fill'])/3
            row['pay'+str(crew)]=pay(protected)
            row['open'+str(crew)]=arrival(protected)
        row['aiPay']=row['pay'+str(row['aiCrew'])]
        row['first']=min(x['seconds']+(26+2.4*x['fill'])/2+185/3+x['fill'] for x in choices if x['seconds']>=0)
        row['pathsFailed']=sum(x['seconds']<0 for x in choices)
        nearby=[r for r in edges if r['id']==m and r['side']==side]
        row['gap']=min(r['straight'] for r in nearby)
        row['approach']=min((r['workerRoute'] for r in nearby if r['workerRoute']>=0),default=-1)
        row['detour']=min((r['tankTrunk']/r['straight'] for r in nearby),default=-1)
        row['engineeredPaths']=sum(r['works']>0 for r in choices)
        sectors=[c for c in rings if c['id']==m and c['side']==side and c['sector']!=8]
        near=[c for c in sectors if c['ring']==0]
        mid=[c for c in sectors if c['ring']==1]
        far=[c for c in sectors if c['ring']==2]
        # Independent, dimensioned measurements. Never pass this to an AI.
        row['nearRelief']=max(c['relief'] for c in near)
        row['barrierAsymmetry']=max(c['blocked'] for c in mid)-min(c['blocked'] for c in mid)
        row['openBearing']=max(near,key=lambda c:c['space'])['sector']*45
        row['farBuildBearing']=max(far,key=lambda c:c['space'])['sector']*45
        row['approachSec']=min((r['workerSec'] for r in nearby if r['workerSec']>=0),default=-1)
        row['unresolvedApproaches']=sum(r['workerSec']<0 for r in nearby)
        row['trunkNarrowSamples']=min(r['sampledNecks'] for r in nearby)
        row['nearestSpan']=site['closestSpan']
        row['coveragePercent']=site['intel']*100/site['size']**2
        row['initialMineLit']=protected['initialLit']
        row['publicCount']=len(choices)-int(site['n'])
        row['foundationOre']=3*protected['fill']
        row['firstLead']=min((r['seconds']-protected['seconds'] for r in group
            if r['mine']==side and r['side']!=side and r['seconds']>=0),default='')
        # One mine cannot count as simultaneously exclusive to multiple factions.
        # Test escorting a contested mine with a single rifleman vs no guard.
        for delay in (0,30,60):
            for guard in (0,32):
                values=[]
                for x in choices:
                    if x['seconds']<0:continue
                    rivals=[a['seconds'] for a in group if a['mine']==x['mine'] and a['side']!=side and a['seconds']>=0]
                    share=1/(1+sum(math.exp((x['seconds']-r)/26) for r in rivals))
                    cost=185+3*x['fill']+guard*(1-share)
                    gross=3*max(0,300-delay-x['seconds']-(26+2.4*x['fill'])/2)
                    values.append(share*max(0,gross-cost))
                row[f'net{delay}_{guard}']=sum(sorted(values,reverse=True)[:3])
        tags=[]
        if site['midTpi']>8:tags.append('ridge')
        if site['midHigh']>.2:tags.append('inland')
        if site['midWater']>.05 and row['travel']<26:tags.append('river')
        if site['midOpen']>.55:tags.append('open')
        if site['midGully']>.08 and site['roadNeck']>=4:tags.append('pass')
        row['tags']='+'.join(tags or ['mixed'])
        profiles.append(row)
    return profiles

def write(rows,path):
    with path.open('x',encoding='utf-8',newline='') as f:
        w=csv.DictWriter(f,fieldnames=rows[0].keys())
        w.writeheader()
        for r in rows:w.writerow({k:round(v,4) if isinstance(v,float) else v for k,v in r.items()})

def compare(root):
    rows=evaluate(root)
    if not (root/'profiles.csv').exists():write(rows,root/'profiles.csv')
    maps=set(x['id'] for x in rows)
    def diffs(key):
        for m in maps:
            a=[r[key] for r in rows if r['id']==m]
            yield max(a)-min(a)
    def mean(k):return st.mean(x[k] for x in rows)
    def delta(k):return st.mean(diffs(k))
    return [str(root),len(maps),mean('fill'),mean('pay2'),delta('pay1'),delta('pay2'),max(diffs('pay2')),delta('pay3'),delta('first'),delta('net0_32'),max(diffs('net0_32')),delta('net60_32'),delta('net0_0'),delta('flatLots'),delta('tankExits'),delta('midTpi'),mean('gap'),sum(x['pathsFailed'] for x in rows)]

if __name__=='__main__':
    print('sample,maps,fill,pay2,gap1,gap2,maxGap2,gap3,gapFirst,netGap,netWorst,delayed60,noEscort,spaceGap,exitsGap,tpiGap,distance,missing')
    for arg in sys.argv[1:]:
        print(','.join(str(round(i,2)) if isinstance(i,float) else str(i) for i in compare(Path(arg))))
