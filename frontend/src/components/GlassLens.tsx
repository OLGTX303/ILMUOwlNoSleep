// Lens for the CSS glass (panels, buttons): the backdrop is displaced through a map that pulls it outward from the
// centre, so what is behind is magnified, and bends harder at the rim, like a thick glass edge. Red, green and blue
// are displaced by slightly different amounts for a faint colour fringe. Strength is in pixels (Chromium ignores box units in
// backdrop filters); the map stretches to each element. Chromium only (backdrop-filter: url()); other browsers keep the frosted glass.
const ramp=(dir:'x'|'y')=>{
 const ch=(v:number)=>dir==='x'?`rgb(${Math.round(v*255)},0,0)`:`rgb(0,${Math.round(v*255)},0)`;
 const stops=[[0,1],[.12,.62],[.5,.5],[.88,.38],[1,0]].map(([o,v])=>`<stop offset="${o}" stop-color="${ch(v)}"/>`).join('');
 const [x2,y2]=dir==='x'?[1,0]:[0,1];
 return 'data:image/svg+xml,'+encodeURIComponent(`<svg xmlns="http://www.w3.org/2000/svg" width="100" height="100" preserveAspectRatio="none"><linearGradient id="g" x2="${x2}" y2="${y2}">${stops}</linearGradient><rect width="100" height="100" fill="url(#g)"/></svg>`);
};
const channel=(scale:number,keep:'r'|'g'|'b',out:string)=><>
 <feDisplacementMap in="SourceGraphic" in2="map" scale={scale} xChannelSelector="R" yChannelSelector="G" result={out+'d'}/>
 <feColorMatrix in={out+'d'} type="matrix" values={{r:'1 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 1 0',g:'0 0 0 0 0 0 1 0 0 0 0 0 0 0 0 0 0 0 1 0',b:'0 0 0 0 0 0 0 0 0 0 0 0 1 0 0 0 0 0 1 0'}[keep]} result={out}/>
</>;
export default function GlassLens(){
 return <svg width="0" height="0" style={{position:'absolute'}} aria-hidden="true" focusable="false"><filter id="glass-lens" x="0" y="0" width="100%" height="100%" colorInterpolationFilters="sRGB">
  <feImage href={ramp('x')} x="0" y="0" width="100%" height="100%" preserveAspectRatio="none" result="mx"/>
  <feImage href={ramp('y')} x="0" y="0" width="100%" height="100%" preserveAspectRatio="none" result="my"/>
  <feComposite in="mx" in2="my" operator="arithmetic" k2="1" k3="1" result="map"/>
  {channel(64,'r','cr')}{channel(58,'g','cg')}{channel(52,'b','cb')}
  <feComposite in="cr" in2="cg" operator="arithmetic" k2="1" k3="1" result="crg"/>
  <feComposite in="crg" in2="cb" operator="arithmetic" k2="1" k3="1"/>
 </filter></svg>;
}
