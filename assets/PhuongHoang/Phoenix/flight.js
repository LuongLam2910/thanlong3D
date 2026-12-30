function flight(c,imgs,rig,t){
const phase=t*2*Math.PI
c.save()
c.translate(635,443+14*Math.cos(phase))
c.rotate(.026*Math.sin(phase))
for(let [part,x,y,px,py,w,h,r,kind] of rig){
c.save();c.translate(x,y)
let a=phase
if(kind==='far'||kind==='near'){
a+=kind==='far'?.19:0
let beat=Math.cos(a)
r+=.29*beat
h*=.24+.76*beat
w*=1-.1*Math.sin(a)
}
if(kind==='far'||kind==='back')c.filter='brightness(70%)'
if(part==='head')r+=.055*Math.sin(a-.9)
if(part==='leg')r+=.14*Math.sin(a-.6)
if(part==='tail'||part==='plume')r+=.095*Math.sin(a-1.2+r*4)
c.rotate(r);c.scale(w/512,h/512);c.drawImage(imgs[part],-px,-py);c.restore()
}
c.restore()
}
