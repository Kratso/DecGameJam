/* Codificación de los datos de Cycles. No depende de paquetes de npm.
 * Entrada float32 lineal y normal tangente antes de cuantizar. Salida PNG IEC sRGB para
 * el color y muestras lineales para los datos. El canal alto conserva 16 bits en ambos tamaños.
 */
const fs=require('node:fs'),path=require('node:path'),zlib=require('node:zlib'),assert=require('node:assert')
const root=path.resolve(process.argv[2]), code=process.argv[3], [period,range]=({A1:[2400,5],B1:[1800,5],C1:[2400,6],D1:[2000,12]})[code], K=parseInt(process.argv[4]||'4096'), work=path.join(root,'Samples',code), pad=Math.max(8,K/128), W=K+pad*2
const read=n=>{
 let b=fs.readFileSync(path.join(work,n+K+'.npy')),skip=10+b.readUInt16LE(8),a=b.subarray(10,skip).toString('ascii')
 assert(a.includes("'<f4'")&&a.includes('False')&&a.includes('('+W+', '+W+', 3)'))
 return new Float32Array(b.buffer,b.byteOffset+skip,W*W*3)
}
// Desplazar el origen de proyección 4,6875 mm hacia +U en la calçada para no
// cortar un canto que pasa exactamente por una de las cuatro submuestras de Cycles.
const du=code==='C1' && K===4096 ? 8:0
let table=[]
for(let n=0;n<256;n++){let c=n;for(let j=0;j<8;j++)c=c&1 ? 0xedb88320^(c>>>1) : c>>>1;table.push(c>>>0)}
function be(n){let a=Buffer.alloc(4);a.writeUInt32BE(n>>>0,0);return a}
function chunk(type,data=Buffer.alloc(0)){
 const t=Buffer.from(type,'ascii')
 let crc=0xffffffff
 for(let b of [t,data])for(let i=0;i<b.length;i++)crc=table[(crc^b[i])&255]^(crc>>>8)
 return Buffer.concat([be(data.length),t,data,be(crc^0xffffffff)])
}
function png(file,w,source,channels=3,depth=8){
 const bytes=channels*(depth/8),stride=w*bytes,pic=Buffer.alloc((stride+1)*w)
 // Predictor Paeth reversible. Evita añadir corrección gamma o transparencia a los mapas de datos.
 for(let y=0;y<w;y++){
  let p=y*stride,t=p+y;pic[t++]=4
  for(let x=0;x<stride;x++,p++){
   let l=x>=bytes?source[p-bytes]:0,u=y?source[p-stride]:0,d=y&&x>=bytes?source[p-bytes-stride]:0
   let a=Math.abs(u-d),b=Math.abs(l-d),c=Math.abs(u+l-2*d)
   pic[t++]=source[p]-(a<=b&&a<=c?l:b<=c?u:d)
  }
 }
 const hdr=Buffer.concat([be(w),be(w),Buffer.from([depth,{1:0,3:2,4:6}[channels],0,0,0])])
 fs.writeFileSync(file,Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',hdr),chunk('IDAT',zlib.deflateSync(pic,{level:5})),chunk('IEND')]))
}
let color=read('color'),nc=read('normal'),data=read('datos')
const flat=h=>Math.max(0,Math.min(1,h)),u8=h=>Math.round(flat(h)*255)
const gamma=h=>u8(h<.0031308?12.92*h:1.055*Math.pow(h,1/2.4)-.055)
let lin=new Uint8Array(65537)
for(let i=0;i<lin.length;i++)lin[i]=gamma(i/65536)
const srgb=h=>lin[Math.round(flat(h)*65536)]
// Horizonte local a 12 azimuts en una altura periódica. Es una aproximación de contacto
// para el detalle de las juntas, sin GI de la plaza o dirección de sol horneada.
function occlusion(){
 let occ=new Float32Array(K*K),z=new Float32Array(K*K)
 let mm=period/K,passes=12
 for(let j=0;j<K;j++)for(let i=0;i<K;i++)z[j*K+i]=range*data[3*((j+pad)*W+i+pad+du)]
 for(let d=0;d<passes;d++){
  const theta=d*Math.PI*2/passes,steps=[],seen=new Set()
  for(let radius of [1.4,2.4,3.8,5.5,8,11,15,20,26]){
   let x=Math.round(radius*Math.cos(theta)/mm),y=Math.round(radius*Math.sin(theta)/mm),id=y*K+x
   if(!id||seen.has(id))continue
   seen.add(id)
   let r=Math.sqrt(x*x+y*y)*mm
   steps.push([x,y,(1-.48*r/28)/r])
  }
  let slope=new Float32Array(K)
  for(let j=0;j<K;j++){
   let row=j*K;slope.fill(0)
   for(let [x,y,inv] of steps){
    let other=((j+y)&(K-1))*K
    for(let i=0;i<K;i++) {
     let dy=(z[other+((i+x)&(K-1))]-z[row+i]-.025)*inv
     if(dy>slope[i])slope[i]=dy
    }
   }
   for(let i=0;i<K;i++){let p=slope[i]*slope[i];occ[row+i]+=p/(1+p)}
  }
 }
 for(let i=0;i<occ.length;i++)occ[i]=Math.max(.36,1-.93*occ[i]/passes)
 return occ
}
const occ=occlusion()
console.log(code+' · Horizonte listo')
function format(mult){
 let w=K/mult,z=w*w,lod=K===4096?w/1024+'K':'test'+w,dir=K===4096?path.join(root,'Maps',lod):path.join(work,lod)
 fs.mkdirSync(dir,{recursive:true})
 let base=Buffer.alloc(z*3),nmap=Buffer.alloc(z*3),ao=Buffer.alloc(z),rough=Buffer.alloc(z),pack=Buffer.alloc(z*4),height=Buffer.alloc(z*2),depth=Buffer.alloc(z*2)
 let inv=1/(mult*mult),clipped=0
 for(let y=0,i=0;y<w;y++)for(let x=0;x<w;x++,i++){
  let r=0,g=0,b=0,X=0,Y=0,Z=0,h=0,rf=0,o=0
  for(let k=0;k<mult;k++)for(let j=0;j<mult;j++){
   let px=x*mult+j,py=y*mult+k,t=3*((py+pad)*W+px+pad+du)
   r+=color[t];g+=color[t+1];b+=color[t+2]
   X+=nc[t]-.5;Y+=nc[t+1]-.5;Z+=nc[t+2]-.5
   h+=data[t];rf+=data[t+1];o+=occ[py*K+px]
  }
  if(Math.max(r,g,b)*inv>1.0)clipped++
  base[i*3]=srgb(r*inv);base[i*3+1]=srgb(g*inv);base[i*3+2]=srgb(b*inv)
  let length=Math.sqrt(X*X+Y*Y+Z*Z)
  if(length<.1||!Number.isFinite(length)||Z<-.03)throw Error('Normal inválida en '+x+', '+y)
  let scale=.5/length
  nmap[i*3]=u8(.5+X*scale);nmap[i*3+1]=u8(.5+Y*scale);nmap[i*3+2]=u8(.5+Z*scale)
  let high=Math.round(65535*flat(h*inv))
  height.writeUInt16BE(high,2*i);depth.writeUInt16BE(65535-high,2*i)
  rough[i]=u8(rf*inv);ao[i]=u8(o*inv)
  pack[i*4]=0;pack[i*4+1]=ao[i];pack[i*4+2]=0;pack[i*4+3]=255-rough[i]
 }
 const write=(key,values,ch,bits)=>png(path.join(dir,code+'_'+key+'.png'),w,values,ch,bits)
 write('BaseColor',base,3);write('Normal',nmap,3);write('Height16',height,1,16);write('Depth16',depth,1,16)
 write('Roughness',rough,1);write('AO',ao,1);write('MetalAOGloss',pack,4)
 if(mult===2){
  // Pack the shader inputs separately. The high-precision maps above stay editable.
  const runtime=path.join(root, K===4096?'Textures':'Proof')
  fs.mkdirSync(runtime,{recursive:true})
  const surface=Buffer.alloc(z*3)
  for(let i=0;i<z;i++){
   surface[i*3]=Math.round(255*height.readUInt16BE(i*2)/65535)
   surface[i*3+1]=ao[i]
   surface[i*3+2]=255-rough[i]
  }
  for(const [suffix,buf] of [['Color',base],['Normal',nmap],['Surface',surface]])png(path.join(runtime,code+'_'+suffix+'.png'),w,buf,3)
 }
 console.log(code,w,'px. Fuera de gama',100*clipped/z,'%')
}
format(2);format(1)
