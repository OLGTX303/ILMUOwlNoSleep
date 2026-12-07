// Types for the vendored LiquidGlass build (only what this app uses).
export type GlassConfig={blurAmount:number;refraction:number;chromAberration:number;edgeHighlight:number;specular:number;fresnel:number;distortion:number;cornerRadius:number;zRadius:number;opacity:number;saturation:number;tintStrength:number;brightness:number;shadowOpacity:number;shadowSpread:number;shadowOffsetY:number;floating:boolean;button:boolean;bevelMode:0|1};
export declare class LiquidGlass{
 static init(o:{root:HTMLElement;glassElements?:ArrayLike<HTMLElement>;defaults?:Partial<GlassConfig>}):Promise<LiquidGlass>;
 readonly fps:number;
 markChanged(el?:HTMLElement):void;
 destroy():void;
}
