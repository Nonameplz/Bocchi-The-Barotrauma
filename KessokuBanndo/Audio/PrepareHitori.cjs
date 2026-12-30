const fs=require('fs'),cp=require('child_process')
const [dir,ff]=process.argv.slice(2),rate=44100,n=t=>Math.round(rate*t)
if(!dir||!ff)throw Error('Usage: node PrepareHitori.cjs <WAV directory> <ffmpeg path>')
const dest=require('path').join(__dirname,'Hitori')
fs.mkdirSync(dest,{recursive:true})
function cut(id,start,end,speed,peak,tail=.026){
 const b=fs.readFileSync(dir+'/houtengdu('+id+').wav'),off=b.indexOf('data')+8
 let x=[],prev=0,high=0
 for(let i=0;i<n((end-start)/speed);i++){
  const j=n(start)+i*speed,p=off+4*Math.floor(j),t=j%1
  const v=(1-t)*(b.readInt16LE(p)+b.readInt16LE(p+2))+t*(b.readInt16LE(p+4)+b.readInt16LE(p+6))
  high=.982*(high+v-prev);prev=v
  x.push(high*Math.sin(Math.PI/2*Math.min(1,i/n(.007),((end-start)/speed-i/rate)/tail))**2)
 }
 const a=peak/Math.max(...x.map(Math.abs))
 return x.map(e=>e*a)
}
let preview=[]
function encode(name,events){
 const out=Array(Math.max(...events.map(([t,a])=>n(t)+a.length))+n(.018)).fill(0)
 for(const [t,a] of events)a.forEach((v,i)=>out[n(t)+i]+=v)
 const raw=Buffer.from(new Float32Array(out).buffer)
 cp.execFileSync(ff,['-v','error','-y','-f','f32le','-ar','44100','-ac','1','-i','pipe:0','-c:a','libvorbis','-q:a','6',dest+'/'+name+'.ogg'],{input:raw})
 console.log(name,out.length/rate,10*Math.log10(out.reduce((s,x)=>s+x*x,0)/out.length))
 preview.push(raw,Buffer.alloc(n(.48)*4))
}
encode('Hurt1',[[0,cut(7,.12,.388,1.03,.69,.047)],[.211,cut(10,1.966,2.254,1.08,.13,.05)]])
encode('Hurt2',[[0,cut(8,.421,.646,.968,.68)],[.202,cut(8,4.04,4.32,1.12,.14)]])
encode('Hurt3',[[0,cut(10,2.538,2.676,1.02,.70)],[.106,cut(11,3.04,3.26,1.07,.28,.06)]])
encode('Retch1',[[0,cut(10,.085,.212,.91,.42)],[.152,cut(11,3.035,3.30,.86,.76)],[.31,cut(8,.2,.435,.87,.19)],[.62,cut(8,5.012,5.113,.89,.50)],[.697,cut(10,1.965,2.265,.87,.22)]])
encode('Retch2',[[0,cut(8,.24,.447,1.05,.21)],[.164,cut(10,.321,.532,.89,.67,.069)],[.397,cut(8,5.02,5.12,.83,.57)],[.480,cut(11,3.045,3.289,.97,.46)],[.623,cut(8,4.04,4.31,.88,.19)]])
cp.execFileSync(ff,['-v','error','-y','-f','f32le','-ar','44100','-ac','1','-i','pipe:0','-c:a','pcm_s16le',__dirname+'/Hitori-Voice-0.7.9.wav'],{input:Buffer.concat(preview)})
