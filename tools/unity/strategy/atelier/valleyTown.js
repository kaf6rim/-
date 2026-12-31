// The skirt is below the threshold. It meets a retained one-block terrace.
function footing(w,d){
 part('retaining_courses')
 B('stone',0,-.415,0,w,1.31,d,.07)
 B('ash',0,.04,0,w+.064,.21,d+.064,.075)
 B('slab',0,.223,0,w+.07,.185,d+.07,.074)
}
function heap(x,y,z,r,n=31){
 part('collapse')
 for(let i=0;i<n;i++){
   let a=i*2.4,t=Math.sqrt(i/n),h=(1-t)*r*.63,u=x+t*r*Math.cos(a),v=z+t*r*Math.sin(a)*.77
   let d=.18+.35*noise(i,67)
   if(h>.1)B(i%3?'ash':'brick',u,y+h*.43,v,d*1.42,h,d*1.51,.24)
   beam(['slab','brick','rust','burn','rubble'][i%5],[u-d*.44,y+h+.076,v-.06],[u+d*.44,y+h+.18,v+.12],d*.77,.22,.17)
 }
}
function weeds(x,y,z,r){
 part('succession')
 for(let j=0;j<9;j++){
   let a=j*2.4
   beam(j%2?'leaf':'grass',[x,y,z],[x+Math.sin(a)*r*.54,y+r*(.4+.73*noise(j,8)),z+Math.cos(a)*r*.5],r*.18,r*.13)
 }
}
function ivy(x,y,z,n=6){
 part('creeper')
 for(let i=0;i<n;i++){
   B(i%2?'leaf':'oak1',x+Math.sin(i)*.126,y-i*.254,z,.41,.363,.19)
   if(i%3)B('grass',x+.21,y-i*.254+.08,z+.06,.36,.24,.174)
 }
}
function rail(a,b,h=.64){
 let top=p=>[p[0],p[1]+h,p[2]]
 for(let p of [a,b])beam('rust',p,top(p),.076)
 beam('ash',top(a),top(b),.09)
}
function walkup(heavy){
 // A through stair and open balcony on the intact elevation. The destroyed
 // end bay exposes party walls, damaged joists, and the line of the old rooms.
 footing(10.57,6.42)
 const floors=heavy?3:4
 for(let i=0;i<floors;i++){
   part('floor_'+i)
   let y=.32+i*2.47, last=heavy?[4,3,2][i]:[4,4,4,3][i]
   for(let j=0;j<last;j++){
     let x=-3.9+j*2.6,damaged=j===last-1
     B(damaged?'ash':'stone',x,y+.064,-.32,2.594,.167,5.57)
     for(let s of sides){
       let z=s>0?2.39:-2.97,k=damaged&&heavy?'ash':i%2?'plaster':'rubble'
       B('brick',x-1.16,y+1.24,z,.276,2.4,.277)
       B(k,x+.12,y+2.21,z,2.32,.48,.248)
       if(j!==1||s<0)B(k,x+.12,y+.475,z,2.32,.752,.249)
       if(damaged&&i>=1&&s>0)continue
       B('door',x+.1,y+1.41,z,.11,1.16,.17)
       B('zinc',x+.12,y+1.71,z,2.32,.098,.148)
       if((i+j)%3===0)B('pane',x-.42,y+1.27,z-.03,.954,.748,.082)
       if(j!==1||s<0)B('slab',x+.135,y+.83,z,2.34,.105,.393)
     }
     if(j===0||j===2)B(j?'rubble':'brick',x-1.17,y+1.26,-.29,.26,2.36,5.29)
     if(!damaged||i===0)B('soot',x,y+1.24,-1.46,2.59,2.32,.17)
     if(i&&j<2){
       B('slab',x,y+.07,2.85,2.59,.16,.82)
       rail([x-1.24,y+.12,3.18],[x+1.24,y+.12,3.18],.81)
       for(let m=-2;m<=2;m++)B('rust',x+.422*m,y+.51,3.18,.055,.74,.055)
     }
   }
   part('stairwell')
   if(i<floors-1)for(let t=0;t<10;t++)B('stone',-1.25,y+.14+.247*t,1.76-.321*t,1.44,.25,.354)
   if(last===4)B(i===floors-1?'burn':'brick',5.05,y+1.18,-.79,.242,2.26,4.39)
   if(heavy&&i>0){
     let x=last*2.6-5.2
     beam('stone',[x-.16,y+.1,-.91],[x+2.06,y-1.97,-.52],2.37,.2)
     for(let m=0;m<4;m++)beam('rust',[x-.45,y,-.52+m*.64],[x+.95,y-.6+m*.11,-.5+m*.61],.068)
   }
 }
 part('roof')
 let y=.32+floors*2.47, end=heavy?0:2.6
 B('slab',(end-5.2)/2,y,-.26,end+5.21,.214,5.78)
 B('roof',(end-5.2)/2,y+.16,-.28,end+5.17,.13,5.44)
 B('brick',-5.06,y+.29,-.25,.2,.53,5.8)
 B('ash',-3.92,y+.68,-1.63,1.04,1.27,.82)
 for(let t of sides)drum('rust',-3.92+t*.23,y+1.48,-1.63,.32,.54,8)
 for(let i=0;i<6;i++)beam('burn',[end-.55,y,-2.66+i*.88],[end+1+noise(2,i),y-.19-i*.286,-2.56+i*.84],.17,.26)
 ivy(-4.94,y+.08,2.62,10);ivy(-2.49,2.91,3.17,5)
 heap(3.36,.34,1.6,1.51);weeds(4.58,.3,2.66,.76)
}
designs.valley_tenement=()=>walkup(false)
designs.valley_breach=()=>walkup(true)

designs.valley_cottage=()=>{
 footing(6.59,4.65)
 part('fireplace')
 B('brick',-2.3,2.96,-.59,.94,5.72,.91)
 B('ash',-2.3,5.75,-.59,1.12,.26,1.09)
 B('burn',-2.3,5.9,-.59,.73,.14,.63)
 for(let s of sides){
   B('brick',-.28,1.6,2.1*s,.43,2.59,.3)
   B('rubble',-1.82,.72,2.1*s,2.65,.82,.31)
   B('plaster',-1.82,2.67,2.1*s,2.65,.52,.31)
   B('door',-1.72,1.74,2.1*s,.121,1.36,.211)
   B('brick',-3.06,1.61,2.1*s,.363,2.63,.32)
   B('brick',2.18,s===1?.63:1.51,2.1*s,1.88,s===1?.63:2.39,.32)
 }
 B('plaster',-3.09,1.59,0,.24,2.62,4.16)
 for(let k=0;k<5;k++)B('plaster',-3.09,3+k*.283,0,.24,.29,4-.8*k)
 part('rafters')
 for(let x of [-3,-1.6,-.2,1.2,2.6])for(let s of sides){
   let intact=x<.5||s<0
   beam(x>0?'burn':'door',[x,4.49,0],[x,intact?2.94:4.13,s*(intact?2.31:.56)],.186,.186)
   if(x<-.4||s<0)beam('tile',[x+.39,4.58,0],[x+.39,3.05,s*2.36],1.38,.169)
 }
 beam('burn',[-3,4.46,0],[2.79,4.46,0],.176)
 beam('wood',[.26,2.86,2.17],[2.73,.51,1.71],.24)
 ivy(-2.94,3.01,2.35);heap(1.64,.33,1.26,1.09);weeds(2.81,.3,.41,.68)
}

designs.valley_tower=()=>{
 footing(4.72,4.72)
 part('riser')
 drum('ash',0,3.77,0,1.11,7.21,8)
 for(let i=1;i<8;i++)drum('rust',0,i,0,1.21,.134,8)
 for(let s of sides)for(let t of sides){
   part('trestle')
   B('stone',s*1.74,.7,t*1.74,.94,.84,.94,.21)
   beam('rust',[s*1.74,.64,t*1.74],[s*1.34,7.4,t*1.34],.34)
   for(let i=0;i<2;i++){
     let a=1.72-.2*i,b=a-.2,y=1+i*3.14
     beam('plate',[s*a,y,t*a],[-s*b,y+3.14,t*b],.116)
     beam('ash',[s*a,y,t*a],[s*b,y+3.14,-t*b],.118)
     B('rust',s*a,y,0,.18,.15,a*2)
   }
 }
 part('riveted_cistern')
 Y(['rust','roof','zinc','roof','rust','plate'],[[7.19,0,0,3.56,3.56],[7.57,0,0,4.48,4.48],[8.72,0,0,4.48,4.48],[9.19,0,0,4.48,4.48],[10.4,0,0,4.48,4.48],[10.56,0,0,4.62,4.62],[11.19,0,0,.76,.76]],12)
 for(let y of [7.61,8.71,9.24,10.42])drum('rust',0,y,0,4.61,.116,12)
 drum('ash',0,11.3,0,.65,.18)
 for(let j=0;j<12;j++){
   let a=TAU*j/12
   beam('rust',[2.241*Math.sin(a),7.57,2.241*Math.cos(a)],[2.241*Math.sin(a),10.52,2.241*Math.cos(a)],.07)
 }
 for(let j=0;j<5;j++)B('rust',.27*j-.83,8.46-j*.105,2.19,.164,1.18-j*.161,.119)
 part('inspection_ladder')
 for(let s of sides)B('rust',s*.32,3.94,1.91,.076,7.23,.099)
 for(let i=0;i<23;i++)B('zinc',0,.56+i*.302,1.921,.63,.068,.08)
 for(let y of [2,4,6])B('ash',0,y,1.13,.21,.14,1.64)
 weeds(-1.26,.28,1.72,.92);heap(.74,.33,-1.38,.88,16)
}
designs.valley_pump=()=>{
 footing(8.61,6.56)
 part('pump_hall')
 B('brick',-3.91,2.37,-.66,.47,4.13,4.64)
 B('brick',-.9,2.34,-2.82,6.47,4.09,.35)
 B('ash',1.83,1.19,-.61,.35,1.91,4.4)
 for(let j=0;j<4;j++){
   let x=-3.83+j*1.91
   B('brick',x,2.34,1.42,.41,4.15,.47)
   B('slab',x,3.81,1.42,.53,.196,.54)
   if(j===3)break
   B('stone',x+.95,.81,1.42,1.55,1.04,.31)
   B('plaster',x+.95,3.95,1.42,1.57,.78,.3)
   B('zinc',x+.956,2.41,1.42,.084,2.31,.13)
   B('ash',x+.96,2.94,1.42,1.51,.108,.16)
   if(j!==2)B('pane',x+.56,2.13,1.42,.651,1.49,.086)
   for(let s of sides){
     beam('rust',[x,5.43,-.65],[x,4.36,-.65+s*2.44],.17)
     if(j!==2||s===-1)beam('roof',[x+.88,5.49,-.65],[x+.88,4.41,-.65+s*2.48],1.905,.133)
   }
 }
 B('rust',-1.14,5.43,-.65,6.06,.18,.26)
 beam('burn',[1.9,5.42,-.65],[1.9,4.32,1.44],.154)
 beam('ash',[-.21,4.42,1.43],[1.94,3.19,1.51],.19)
 part('flue')
 Y(['brick','ash','brick','burn'],[[.24,2.96,-2.15,1.41,1.41],[3.24,2.96,-2.15,1.21,1.21],[3.46,2.96,-2.15,1.28,1.28],[7.7,2.96,-2.15,.85,.85],[8,2.96,-2.15,1,1]],8)
 drum('soot',2.96,8.02,-2.15,.75,.06,8)
 part('intake')
 for(let x of [-2.75,-1.04,.67]){
   tube('plate',x,.87,1.56,.69,3.19)
   for(let z of [1.71,2.71,3.09])tube('rust',x,.87,z,.86,.13)
   tube('soot',x,.87,3.164,.473,.045)
   drum('zinc',x,1.44,2.22,.16,.6,6)
   for(let j=0;j<6;j++){
     let p=a=>[x+.37*Math.sin(a),1.73,2.22+.37*Math.cos(a)]
     beam('rust',p(j*TAU/6),p((j+1)*TAU/6),.092);beam('rust',[x,1.73,2.22],p(j*TAU/6),.064)
   }
 }
 drum('roof',3.09,.98,.29,1.84,1.32,10)
 drum('rust',3.09,1.66,.29,1.94,.1,10)
 drum('soot',3.09,1.73,.29,1.54,.08,10)
 ivy(-3.94,4.41,1.73,9);heap(2.99,.34,2.26,.93,21);weeds(-3.98,.31,2.65,.61)
}

designs.valley_battery=()=>{
 part('gun_pit')
 drum('stone',0,-.35,0,6.47,1.47,12)
 drum('burn',0,.39,0,5.88,.104,12)
 for(let j=0;j<16;j++){
   if([2,3,8,9].includes(j))continue
   let p=a=>[2.91*Math.sin(a),.69,2.91*Math.cos(a)]
   const a=(j-.47)*TAU/16,b=(j+.47)*TAU/16
   beam('rubble',p(a),p(b),.76,.68,.17)
   if(j!==0&&j!==4&&j!==10)beam('slab',p(a).map((x,i)=>i===1?1.155:x),p(b).map((x,i)=>i===1?1.155:x),.73,.31,.12)
 }
 part('traverse')
 drum('rust',0,.65,-.59,2.76,.43,12)
 drum('ash',0,.96,-.59,2.26,.32,12)
 axle('rust',0,1.69,-.54,.79,2.24)
 for(let s of sides){
   B('plate',s*.81,1.49,-.59,.35,1.06,1.28,.32)
   beam('drab',[s*.59,1.68,.38],[s*1.44,1.68,.14],.185,1.73)
   B('rust',s*.83,2.19,.26,.33,.31,.16)
 }
 B('rust',0,1.73,-1.45,1.07,.84,1.65,.29)
 Z(['ash','rust','burn','plate','ash'],[[-.94,0,1.69,.72,.72],[.64,0,1.82,.66,.66],[.85,0,1.86,.74,.74],[1.32,0,1.93,.41,.41],[2.98,0,2.18,.34,.34],[3.36,0,2.22,.44,.44]],8)
 tube('soot',0,2.22,3.37,.26,.04)
 beam('rust',[-.28,1.97,-.47],[-.28,2.19,1.37],.17)
 heap(1.94,.38,1.61,.83,14);weeds(-2.02,.4,-1.23,.74)
}

designs.valley_fountain=()=>{
 part('dry_basin')
 drum('stone',0,-.367,0,4.81,1.485,12)
 drum('ash',0,.36,0,4.36,.081,12)
 for(let j=0;j<12;j++)if(j!==3&&j!==4){
   let p=a=>[2.14*Math.sin(a),.56,2.14*Math.cos(a)]
   beam('plaster',p((j-.48)*TAU/12),p((j+.48)*TAU/12),.34,.42,.24)
 }
 part('broken_font')
 Y(['stone','slab','rubble','slab','stone'],[[.31,0,0,1.49,1.49],[.68,0,0,1.34,1.34],[1.21,0,0,.44,.44],[1.53,0,0,1.96,1.96],[1.69,0,0,2.09,2.09],[1.73,0,0,1.83,1.83]],10)
 drum('rust',0,1.91,0,.21,.51,8)
 heap(1.29,.42,.89,.62,12);weeds(-1.04,.41,-.83,.69);weeds(.4,.41,1.4,.53)
}
designs.valley_yard=()=>{
 part('split_paving')
 for(let i=-2;i<=2;i++)for(let j=-1;j<=1;j++){
   if(i+j>1||i===-2&&j===1)continue
   B(i%2?'stone':'slab',i*.93,.037,j*.89,.917,.11,.878,.082)
 }
 part('fallen_fence')
 for(let t of [-1,0,1])B(t?'ash':'wood',.33,.132,t*.46,3.74,.111,.22)
 for(let j=-2;j<3;j++)beam('door',[j*.71+.26,.23,-.66],[j*.71+.35,.19,.76],.13,.109)
 weeds(-1.86,.05,.62,.48);weeds(1.4,.05,1.07,.44)
}

// Infill along the same 11 x 7 street line. A recessed market loggia under two
// occupied floors; the far bay has shed its canopy and half of the pitched roof.
designs.valley_arcade=()=>{
 footing(10.61,6.51)
 part('shopfronts')
 B('brick',0,1.59,-2.87,10.22,2.58,.42)
 for(let j=0;j<4;j++){
   let x=-3.84+j*2.56
   B('burn',x,1.56,1.16,2.51,2.45,.31)
   B('zinc',x,2.46,1.39,2.36,.41,.13)
   B('door',x+.6,1.32,1.37,.82,1.87,.13)
   for(let m=-1;m<=0;m++)B('pane',x-.09+m*.76,1.48,1.37,.62,1.27,.14)
   for(let m=-1;m<=1;m++)B('ivory',x+m*.48,2.46,1.48,.21,.17,.082)
   if(j===3)continue
   for(let m=0;m<5;m++)beam(m%2?'plaster':'tile',[x-1+m*.5,2.2,1.45],[x-1+m*.5,1.85,2.77],.485,.092)
 }
 for(let x of [-5,5])B('plaster',x,1.56,-.88,.27,2.52,4.35)
 for(let i=0;i<5;i++){
   let x=-5+i*2.5
   B('brick',x,1.59,2.89,.34,2.58,.39)
   B('slab',x,.62,2.89,.51,.61,.53)
 }
 part('rooms')
 B('slab',0,2.84,0,10.52,.23,6.31)
 for(let j=-2;j<=2;j++){
   let x=j*2.04
   for(let s of sides){
     B('plaster',x,3.37,s*2.94,2.036,.91,.26)
     B('rubble',x,5.25,s*2.94,2.036,.57,.26)
     B('brick',x-.81,4.44,s*2.94,.425,1.21,.27)
     if(j!==2)B('roof',x,4.42,s*2.95,.11,1.25,.25)
     B('slab',x,3.81,s*2.94,1.99,.127,.48)
   }
   B('door',x,4.23,-1.62,2.046,2.63,.18)
 }
 for(let x of [-5,5])for(let i=0;i<5;i++)B('rubble',x,5.67+i*.295,0,.24,.31,5.67-i*1.14)
 for(let s of sides){
   B('plaster',s*5,4.17,0,.24,2.55,5.72)
   B('brick',s*5,4.18,-.21,.26,2.55,.62)
   part('broken_tiles')
   for(let j=0;j<8;j++){
     let x=-4.53+j*1.293
     if(j>=5&&j<7&&s>0)beam('burn',[x,7.17,0],[x,5.49,3.03],.18)
     else beam('tile',[x,7.17,0],[x,5.49,3.19*s],1.28,.19)
   }
 }
 B('brick',-3.98,7,-.92,.84,1.56,.76);B('ash',-3.98,7.81,-.92,1.11,.16,1.01)
 ivy(-4.83,5.61,3.18,11);heap(3.66,.319,2,1.22,18)
}

// Collapsed sawtooth textile shed. Leave the hot end open around its shafts.
designs.valley_mill=()=>{
 footing(10.65,6.44)
 part('brick_shell')
 B('brick',0,1.85,-2.93,10.24,3.22,.41)
 B('brick',-4.96,2.02,-.08,.38,3.59,6.06)
 for(let j=0;j<6;j++){
   let x=-4.96+j*1.97,h=j>3?.71:3.74
   B(j>3?'ash':'brick',x,.29+h/2,2.94,.39,h,.42)
   if(j===5)break
   B('rubble',x+.97,.62,2.93,1.63,.71,.29)
   if(j<3){
     B('ash',x+.97,3.57,2.93,1.64,.52,.33)
     for(let v=1;v<4;v++)B('rust',x+v*.49,2.12,2.93,.079,2.36,.12)
     B('zinc',x+.99,2.47,2.93,1.74,.088,.099)
   }
 }
 part('north_lights')
 for(let j=0;j<2;j++){
   let z=j*3-3
   for(let i=0;i<5;i++){
     let x=-4.07+i*2.05
     if(i>2&&j===1){
       beam('burn',[x,5.08,z],[x+.25,1.13,z+2.39],.241)
       continue
     }
     beam('zinc',[x,5.13,z],[x,3.73,z+3.03],2.038,.169)
     B('pane',x,4.35,z,1.91,1.39,.13)
     B('rust',x-.98,4.35,z,.12,1.74,.16)
   }
   B('ash',0,3.63,z,10.39,.236,.22)
   for(let s of sides)B('brick',s*5,2.02,z,.34,3.48,.34)
 }
 part('drive')
 axle('burn',3.24,1.21,.14,1.68,1.26);axle('rust',3.24,1.21,.14,1.27,1.34)
 B('brick',-3.87,3.41,-1.52,1.15,6.31,1.03)
 B('ash',-3.87,6.57,-1.52,1.32,.21,1.22)
 beam('rust',[.9,3.62,2.9],[4.05,.64,2.71],.29)
 heap(3.61,.3,1.64,1.5,31);weeds(4.58,.32,2.61,.66);ivy(-4.87,3.87,3.17)
}
designs.valley_barn=()=>{
 footing(7.62,4.71)
 part('shed')
 B('door',0,1.6,-2.12,7.25,2.62,.29)
 for(let s of sides){
   B('brick',3.57*s,1.57,-.06,.27,2.55,4.4)
   B('plaster',s*2.48,1.55,2.09,2.33,2.54,.21)
   B('burn',s*1.41,1.54,2.13,.21,2.55,.28)
   for(let i=0;i<3;i++)B('brick',s*3.57,3.03+i*.42,0,.28,.45,3.81-i*1.31)
 }
 B('wood',-.71,1.49,2.17,1.23,2.39,.18)
 beam('ash',[-1.28,.42,2.28],[-.17,2.53,2.28],.13)
 B('rust',0,2.82,2.17,7.39,.21,.25)
 part('broken_roof')
 for(let s of sides)for(let j=0;j<6;j++){
   let x=-3.16+j*1.265
   if((j===1||j===2)&&s>0||j===2)beam('burn',[x,4.28,0],[x,2.94,s*2.23],.144)
   else beam('roof',[x,4.34,0],[x,2.94,s*2.37],1.251,.161)
 }
 B('rust',0,4.32,0,7.46,.11,.14)
 heap(.81,.321,1.26,1.04,18);ivy(2.94,2.89,2.26,8)
}
