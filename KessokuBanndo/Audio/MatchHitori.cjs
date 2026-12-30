// Usage: node MatchHitori.cjs <Barotrauma> <reference directory> <ffmpeg.exe> [local comparison.wav]
const fs=require('node:fs'), path=require('node:path'), cp=require('node:child_process')
const [game,refs,ff]=process.argv.slice(2)
if(!game||!refs||!ff)throw Error('Expected game, reference and FFmpeg paths')
const rate=44100,N=2048,hop=N/4
const flags=['-v','error','-y'],pcm=['-f','f32le','-ar','44100','-ac','1']
const read=file=>{
  const b=cp.execFileSync(ff,[...flags,'-i',file,...pcm,'pipe:1'],{maxBuffer:16000000})
  const samples=new Float32Array(b.buffer,b.byteOffset,b.length/4)
  if(!file.endsWith('.ogg'))return samples
  // The bundled FFmpeg can return the full padded final Vorbis block.
  const ogg=fs.readFileSync(file)
  const count=Number(ogg.readBigUInt64LE(ogg.lastIndexOf('OggS')+6))
  if(count<=0||count>samples.length)throw Error('Unexpected Ogg granule: '+file)
  return samples.subarray(0,count)
}
const write=(file,data,codec)=>cp.execFileSync(ff,[...flags,...pcm,'-i','pipe:0',...codec,file],{input:data})
const array=(n,f)=>Float64Array.from({length:n},(_,i)=>f(i))
const win=array(N,i=>.5-.5*Math.cos(2*Math.PI*i/N))
const cos=array(N,i=>Math.cos(2*Math.PI*i/N)),sin=array(N,i=>Math.sin(2*Math.PI*i/N))
const rms=x=>Math.sqrt(x.reduce((s,v)=>s+v*v,0)/x.length)
const db=x=>20*Math.log10(x+1e-10)
const limit=(x,a,b)=>Math.max(a,Math.min(b,x))
function fft(x,y,inverse=false){
  for(let i=1,j=0;i<N;i++){
    let b=N>>1
    for(;j&b;b>>=1)j^=b
    j^=b
    if(i<j){[x[i],x[j]]=[x[j],x[i]];[y[i],y[j]]=[y[j],y[i]]}
  }
  for(let w=1;w<N;w*=2)for(let i=0;i<N;i+=2*w)for(let j=0;j<w;j++){
    const k=j*N/(2*w),c=cos[k],s=inverse?sin[k]:-sin[k],a=i+j,b=a+w
    const u=c*x[b]-s*y[b],v=s*x[b]+c*y[b]
    x[b]=x[a]-u;y[b]=y[a]-v;x[a]+=u;y[a]+=v
  }
}
// Smooth across harmonics. Reference frames contribute only band energies.
const hz=[0,250,500,750,1000,1300,1600,1900,2200,2500,2800,3100,3450,3850,4300,4800,5400,6100,7000,8200,9800,12000,15000,22050]
const bands=hz.map(f=>Math.round(f*N/rate))
function frame(a,start){
  const x=array(N,i=>(a[start+i]||0)*win[i]),y=new Float64Array(N)
  const level=db(rms(x))
  fft(x,y)
  const p=array(N/2+1,i=>x[i]**2+y[i]**2)
  const env=hz.map((f,j)=>{
    const width=Math.round((320+f*.09)*N/rate)
    let sum=0,total=0
    for(let k=Math.max(0,bands[j]-width);k<=Math.min(N/2,bands[j]+width);k++){
      const w=(1+Math.cos(Math.PI*(k-bands[j])/width))*.5
      sum+=p[k]*w;total+=w
    }
    return Math.max(-60,db(Math.sqrt(sum/total)/N)-level)
  })
  return {start,x,y,env,level}
}
function active(a){
  const frames=[]
  for(let t=0;t+N<=a.length;t+=hop*2){
    const {level,env}=frame(a,t)
    frames.push({level,env})
  }
  const max=Math.max(...frames.map(f=>f.level))
  return frames.filter(f=>f.level>max-15).map(f=>f.env)
}
const originals=Array.from({length:10},(_,i)=>read(path.join(game,'Content','Characters','Human','female_damage'+(i+1)+'.ogg')))
const reference=Array.from({length:12},(_,i)=>active(read(path.join(refs,'houtengdu('+(i+1)+').wav')))).flat()
const mean=frames=>hz.map((_,j)=>frames.reduce((s,e)=>s+e[j],0)/frames.length)
const src=mean(originals.flatMap(active)),dst=mean(reference)
console.log('Reference frames',reference.length,'band delta dB',dst.map((v,j)=>Math.round(v-src[j])))
// Match similar vowel shapes after removing the average speaker colour.
function gains(env){
  const near=reference.map(e=>{
    let distance=0
    for(let k=1;k<=16;k++)distance+=((e[k]-dst[k])-(env[k]-src[k]))**2
    return {e,distance}
  }).sort((a,b)=>a.distance-b.distance).slice(0,24)
  const target=mean(near.map(f=>f.e))
  return hz.map((f,j)=>{
    const delta=.54*(dst[j]-src[j])+.36*(target[j]-env[j])
    return limit(delta,-8,8)*limit(f/320,0,1)*limit((12500-f)/3800,0,1)
  })
}
// Compress by overlap-adding similar waveforms, then resample to the exact
// input length. Limit each join to +/- 7 ms around its original timestamp.
const pitch=2**(-3/12),formant=1.16
function shift(a){
  const block=640,radius=310
  const tmp=new Float32Array(Math.ceil(a.length*pitch)+block*2)
  const sample=i=>a[i]??0
  for(let t=0;t<tmp.length-block;t+=block){
    const centre=Math.round(t/pitch)
    let best=centre,score=-Infinity
    if(t>0)for(let d=-radius;d<=radius;d++){
      let cross=0,power=1e-8
      for(let i=0;i<block;i+=3){
        const x=tmp[t+i],y=sample(centre+d+i)
        cross+=x*y;power+=x*x+y*y
      }
      const s=2*cross/power-.18*(d/radius)**2
      if(s>score){score=s;best=centre+d}
    }
    for(let i=0;i<block;i++){
      const mix=t===0?1:.5-.5*Math.cos(Math.PI*i/block)
      tmp[t+i]=(1-mix)*tmp[t+i]+mix*sample(best+i)
      tmp[t+block+i]=sample(best+block+i)
    }
  }
  return a.map((_,i)=>{
    const x=i*pitch,k=Math.floor(x),u=x-k
    return tmp[k]*(1-u)+tmp[k+1]*u
  })
}
function bandAt(env,f){
  let i=0
  while(hz[i+1]<f)i++
  return env[i]+(env[i+1]-env[i])*(f-hz[i])/(hz[i+1]-hz[i])
}
function processClip(a){
  const shifted=shift(a)
  const frames=[],out=new Float32Array(a.length)
  for(let t=-N+hop;t<a.length;t+=hop){
    const f=frame(shifted,t)
    const original=frame(a,t).env
    const colour=gains(original)
    // Move the broad resonances independently of pitch. Avoid amplifying
    // high-frequency breath noise and preserve the fundamental.
    f.gain=hz.map((freq,k)=>{
      const warp=limit((freq-300)/600,0,1)*limit((9600-freq)/3900,0,1)
      const delta=bandAt(original,freq/formant)-f.env[k]
      return limit(.92*warp*delta+colour[k],-12,12)
    })
    frames.push(f)
  }
  const max=Math.max(...frames.map(f=>f.level))
  for(const [i,{x,y,start,level}] of frames.entries()){
    const group=frames.slice(Math.max(0,i-2),i+3)
    const gain=mean(group.map(f=>f.gain))
    let before=0,after=0
    // Apply a real, symmetric gain. Keep each original phase and pitch contour.
    for(let k=0,j=0;k<=N/2;k++){
      while(k>bands[j+1])j++
      const t=(k-bands[j])/(bands[j+1]-bands[j])
      const g=10**(((1-t)*gain[j]+t*gain[j+1])*limit((level-max+40)/20,0,1)/20)
      const power=x[k]**2+y[k]**2
      before+=power;after+=power*g*g
      x[k]*=g;y[k]*=g
      if(k>0&&k<N/2){x[N-k]=x[k];y[N-k]=-y[k]}
    }
    const norm=Math.sqrt((before+1e-12)/(after+1e-12))/(1.5*N)
    fft(x,y,true)
    for(let j=Math.max(0,-start);j<Math.min(N,a.length-start);j++)out[j+start]+=x[j]*win[j]*norm
  }
  const scale=rms(a)/rms(out)
  return out.map(v=>{
    const x=v*scale
    return Math.abs(x)<=.74?x:Math.sign(x)*(.74+.17*Math.tanh((Math.abs(x)-.74)/.17))
  })
}
const preview=[],pairs=[]
for(const [i,a] of originals.entries()){
  const dest=path.join(__dirname,'Hitori','Hurt'+(i+1)+'.ogg')
  const b=processClip(a)
  write(dest,Buffer.from(b.buffer),['-c:a','libvorbis','-q:a','7'])
  const c=read(dest)
  if(a.length!==c.length||Math.abs(db(rms(c)/rms(a)))>1||Math.max(...c.map(Math.abs))>=1)
    throw Error('Length or level mismatch: '+dest)
  console.log(i+1,a.length,c.length,'dB change',db(rms(c)/rms(a)).toFixed(2),'peak',db(Math.max(...c.map(Math.abs))).toFixed(2))
  pairs.push(Buffer.from(a.buffer,a.byteOffset,a.byteLength),Buffer.alloc(4*8820),
    Buffer.from(c.buffer,c.byteOffset,c.byteLength),Buffer.alloc(4*22050))
  preview.push(Buffer.from(c.buffer,c.byteOffset,c.byteLength),Buffer.alloc(4*13230))
}
write(path.join(__dirname,'Hitori-Hurt-0.7.11.wav'),Buffer.concat(preview),['-c:a','pcm_s16le'])
if(process.argv[5])write(process.argv[5],Buffer.concat(pairs),['-c:a','pcm_s16le'])
