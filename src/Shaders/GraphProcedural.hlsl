float GraphFilterFinite(float v) { return (asuint(v)&0x7f800000u)!=0x7f800000u ? v : 0; }
int GraphFilterCount(float v, int maximum) { return (int)clamp(floor(GraphFilterFinite(v)+0.5),1,maximum); }
float2 GraphDirection(float angle) { float s,c; sincos(radians(angle),s,c); return float2(c,s); }
float2 GraphPixelateUV(float2 uv,float2 cellSize,float2 offset)
{
    float2 size=max(abs(cellSize),1);
    return ((floor((uv*_CanvasSize.xy-offset)/size)+0.5)*size+offset)*_CanvasSize.zw;
}
float2 GraphRotatePoint(float2 p, float angle) { float2 d=GraphDirection(angle); return float2(d.x*p.x-d.y*p.y,d.y*p.x+d.x*p.y); }
float GraphAngle(float2 p) { return dot(p,p)>1e-20 ? atan2(p.y,p.x) : 0; }
uint GraphHash(uint x) { x^=x>>16; x*=0x7feb352du; x^=x>>15; x*=0x846ca68bu; return x^(x>>16); }
uint GraphHashPoint(float2 p, float seed)
{
    p=float2(p.x==0 ? 0.0 : p.x,p.y==0 ? 0.0 : p.y);
    return GraphHash(asuint(p.x)^GraphHash(asuint(p.y))^GraphHash(asuint(seed)));
}
float GraphHashUnit(uint x) { return (x>>8)*(1.0/16777216.0); }
float GraphRandom(float2 p, float seed) { return GraphHashUnit(GraphHashPoint(p,seed)); }
float GraphRandomRange(float2 seed, float minimum, float maximum) { return lerp(minimum,maximum,GraphRandom(seed,0.0)); }
float4 GraphNoiseSineWave(float4 phase, float2 noiseRange)
{
    phase*=6.28318530718;
    float4 wave = sin(phase);
    float4 difference = wave - sin(phase + 1.0);
    float4 noise = frac(sin(difference * 91.2228) * 43758.5453);
    return wave + lerp(noiseRange.x, noiseRange.y, noise);
}
float4 GraphSawtoothWave(float4 phase) { return 2.0 * (phase - floor(phase + 0.5)); }
float4 GraphSquareWave(float4 phase) { return 1.0 - 2.0 * round(frac(phase)); }
float4 GraphTriangleWave(float4 phase) { return 2.0 * abs(GraphSawtoothWave(phase)) - 1.0; }
float GraphPeriodSum(float2 parts) { return parts.x+parts.y; }
float2 GraphPeriodSum(float4 parts) { return parts.xy+parts.zw; }
float GraphPeriodicPosition(float2 parts) { return frac(frac(parts.x)+frac(parts.y)); }
float2 GraphPeriodicPosition(float4 parts) { return frac(frac(parts.xy)+frac(parts.zw)); }
float GraphPeriodicWidth(float2 parts) { return abs(GraphPeriodSum(ddx(parts)))+abs(GraphPeriodSum(ddy(parts))); }
float2 GraphPeriodicWidth(float4 parts) { return abs(GraphPeriodSum(ddx(parts)))+abs(GraphPeriodSum(ddy(parts))); }
float GraphPulse(float t,float width,float fw)
{
    width=saturate(width); fw=max(fw,1e-5);
    if(width==0 || width==1) return width;
    float start=frac(frac(t)-fw*0.5), tail=frac(fw);
    float covered=min(tail,max(width-start,0))+min(max(tail-(1-start),0),width);
    return saturate((floor(fw)*width+covered)/fw);
}
// Integrate a triangle over a non-wrapping interval using its local trapezoids.
float GraphTriangleArea(float start,float span)
{
    float rising=min(span,max(0.5-start,0)), falling=span-rising;
    return rising*(2*start+rising)+falling*(2*(1-max(start,0.5))-falling);
}
float GraphStripeProfile(float t,float width,float fw,int profile)
{
    if(profile==0) return GraphPulse(t,width,fw);
    t=frac(t); fw=max(fw,1e-5);
    if(profile==1)
    {
        float start=frac(t-fw*0.5), tail=frac(fw), first=min(tail,1-start);
        return saturate((floor(fw)*0.5+GraphTriangleArea(start,first)+GraphTriangleArea(0,tail-first))/fw);
    }
    float a=3.14159265359*fw;
    float attenuation=abs(a)<0.1 ? 1-a*a*(1.0/6.0-a*a/120.0) : sin(a)/a;
    return 0.5+0.5*sin(6.28318530718*t)*attenuation;
}
float GraphCheckerboard(float2 p,float2 fw)
{
    float x=GraphPulse(p.x,0.5,fw.x), y=GraphPulse(p.y,0.5,fw.y); return x+y-2*x*y;
}
float GraphGridPhase(float2 p,float2 width,float2 fw)
{
    float x=GraphPulse(p.x,width.x,fw.x),y=GraphPulse(p.y,width.y,fw.y); return 1-(1-x)*(1-y);
}
float GraphGradientFactor(float2 p,float angle,int mode)
{
    if(mode==0) return dot(p,GraphDirection(angle))+0.5;
    if(mode==1) return length(p)*2;
    return frac(GraphAngle(p)/6.28318530718-angle/360.0);
}
float GraphShapeDistance(float2 uv,float2 center,float2 size,float radius,int kind)
{
    float2 halfSize=max(abs(size)*0.5,1e-7); float2 p=uv-center;
    float r=clamp(radius,0,min(halfSize.x,halfSize.y));
    float2 q=abs(p)-halfSize+(kind==2 ? r : 0);
    return kind==0 ? (length(p/halfSize)-1)*min(halfSize.x,halfSize.y) : length(max(q,0))+min(max(q.x,q.y),0)-(kind==2 ? r : 0);
}
float GraphDistanceMask(float distance,float feather,float fw)
{
    float edge=max(max(fw*0.5,1e-7),max(feather,0)*0.5); return 1-smoothstep(-edge,edge,distance);
}
float GraphDistanceMask(float distance,float feather) { return GraphDistanceMask(distance,feather,fwidth(distance)); }
float GraphSegmentDistance(float2 p,float2 a,float2 b)
{
    float2 ab=b-a; float h=saturate(dot(p-a,ab)/max(dot(ab,ab),1e-14)); return length(p-a-ab*h);
}
float GraphPolygonDistance(float2 uv,float2 center,float2 size,float sides,float innerRadius,float rotation,int kind)
{
    float2 halfSize=max(abs(size)*0.5,1e-7); float2 p=GraphRotatePoint(uv-center,-rotation)/halfSize;
    float count=clamp(round(sides),kind==4 ? 2.0 : 3.0,64.0); float sector=6.28318530718/count;
    float angle=abs(frac(GraphAngle(p)/sector+0.5)-0.5)*sector;
    float2 q=length(p)*float2(cos(angle),sin(angle)); float2 a=float2(1,0);
    float endpoint=kind==4 ? sector*0.5 : sector;
    float2 b=float2(cos(endpoint),sin(endpoint))*(kind==4 ? clamp(innerRadius,0.001,1.0) : 1.0);
    float2 ab=b-a, aq=q-a; float cross=ab.x*aq.y-ab.y*aq.x;
    float sign=cross>=0 ? -1 : 1;
    if(halfSize.x==halfSize.y) return GraphSegmentDistance(q,a,b)*sign*halfSize.x;
    // Anisotropic scaling destroys the sector's distance metric. Measure in the
    // rotated UV plane against the actual scaled edges, retaining the same contour.
    float2 position=GraphRotatePoint(uv-center,-rotation);
    int vertices=(int)count*(kind==4 ? 2 : 1);
    float step=6.28318530718/vertices;
    float2 direction=float2(cos(step),sin(step)),unit=float2(1,0);
    float2 start=unit*halfSize;
    float minimumSquared=dot(position-start,position-start);
    [loop] for(int i=1;i<=vertices;i++)
    {
        unit=i==vertices ? float2(1,0) : float2(unit.x*direction.x-unit.y*direction.y,unit.x*direction.y+unit.y*direction.x);
        float r=kind==4 && (i&1)!=0 ? clamp(innerRadius,0.001,1.0) : 1;
        float2 end=unit*halfSize*r,edge=end-start;
        float2 delta=position-start-edge*saturate(dot(position-start,edge)/max(dot(edge,edge),1e-14));
        minimumSquared=min(minimumSquared,dot(delta,delta));
        start=end;
    }
    return sqrt(minimumSquared)*sign;
}
// Rounded profile adapted from com.unity.shadergraph 17.7.0.
// Copyright (c) 2020 Unity Technologies ApS. Unity Companion License:
// https://unity.com/legal/licenses/unity-companion-license
// See ThirdPartyNotices.md. This is a signed field, not an exact Euclidean SDF.
float GraphRoundedPolygonDistance(float2 uv,float2 center,float2 size,float sides,float roundness,float rotation)
{
    float2 halfSize=max(abs(size)*0.5,1e-7);
    float2 p=GraphRotatePoint(uv-center,-rotation)/halfSize;
    float count=clamp(round(sides),3.0,64.0),halfAngle=3.14159265359/count;
    float apothem=cos(halfAngle),sector=2*halfAngle;
    float angle=abs(frac((GraphAngle(p)+1.57079632679)/sector+0.5)-0.5)*sector;
    float radial=length(p)/apothem,field=radial*cos(angle);
    float rounding=saturate(roundness);
    // Explicit limits avoid the arc's division by zero at sharp corners and
    // make full rounding a circle (an ellipse after nonuniform Size).
    if(rounding>=1) field=radial;
    else if(rounding>0)
    {
        float remainingAngle=(1-rounding)*halfAngle;
        if(angle>remainingAngle)
        {
            float ratio=tan(remainingAngle)/tan(halfAngle);
            float arcCenter=ratio/apothem,arcRadius=1-ratio;
            float arcAngle=(halfAngle-angle)/rounding;
            float boundary=sqrt(max(arcCenter*arcCenter+arcRadius*arcRadius+
                2*arcCenter*arcRadius*cos(arcAngle),1e-14));
            field=radial/boundary;
        }
    }
    return (field-1)*apothem*min(halfSize.x,halfSize.y);
}
float GraphStarCornerDistance(float2 p,float radius,float2 endDirection)
{
    p.y=max(p.y,0);
    float magnitude=length(p);
    float2 direction=p.y*endDirection.x>p.x*endDirection.y ? endDirection :
        (magnitude>1e-12 ? p/magnitude : float2(1,0));
    float2 delta=p-radius*direction;
    return length(delta)*(dot(delta,direction)>=0 ? 1 : -1);
}
float GraphRoundedStarDistance(float2 uv,float2 center,float2 size,float sides,float innerRadius,float roundness,float rotation)
{
    float rounding=saturate(roundness);
    float result=0;
    if(rounding<=0) result=GraphPolygonDistance(uv,center,size,sides,innerRadius,rotation,4);
    else
    {
        float2 halfSize=max(abs(size)*0.5,1e-7);
        float2 p=GraphRotatePoint(uv-center,-rotation)/halfSize;
        float count=clamp(round(sides),2.0,64.0),halfAngle=3.14159265359/count;
        float sine=0,cosine=0; sincos(halfAngle,sine,cosine);
        float angle=abs(frac(GraphAngle(p)/(2*halfAngle)+0.5)-0.5)*(2*halfAngle);
        float2 q=length(p)*float2(cos(angle),sin(angle));
        float inner=clamp(innerRadius,0.001,1.0),trim=rounding*0.5;
        float2 a=float2(1,0),b=inner*float2(cosine,sine),edge=b-a;
        float edgeLength=length(edge),bend=cosine-inner;
        bool roundInner=abs(bend)>1e-3;
        float2 start=lerp(a,b,trim),end=lerp(b,a,roundInner ? trim : 0);
        float distance=GraphSegmentDistance(q,start,end)*(edge.x*(q.y-a.y)-edge.y*(q.x-a.x)>=0 ? -1 : 1);
        float outerCenter=1-trim*edgeLength*edgeLength/(1-inner*cosine);
        float outerRadius=trim*edgeLength*inner*sine/(1-inner*cosine);
        float outer=GraphStarCornerDistance(q-float2(outerCenter,0),outerRadius,float2(inner*sine,1-inner*cosine)/edgeLength);
        if(abs(outer)<abs(distance)) distance=outer;
        if(roundInner)
        {
            float orientation=bend>0 ? 1 : -1;
            float innerCenter=inner+trim*edgeLength*edgeLength/bend;
            float innerRounding=trim*edgeLength*sine/abs(bend);
            float2 local=float2(orientation*(innerCenter-dot(q,float2(cosine,sine))),q.x*sine-q.y*cosine);
            float notch=-orientation*GraphStarCornerDistance(local,innerRounding,float2(sine,abs(bend))/edgeLength);
            if(abs(notch)<abs(distance)) distance=notch;
        }
        result=distance*min(halfSize.x,halfSize.y);
    }
    return result;
}
float GraphCapsuleDistance(float2 uv,float2 center,float2 size,float rotation)
{
    float2 h=max(abs(size)*0.5,1e-7),p=GraphRotatePoint(uv-center,-rotation);
    if(h.x>h.y) { p.x-=clamp(p.x,-(h.x-h.y),h.x-h.y); return length(p)-h.y; }
    p.y-=clamp(p.y,-(h.y-h.x),h.y-h.x); return length(p)-h.x;
}
float GraphSmoothUnion(float a,float b,float k)
{
    if(k<=0) return min(a,b); float h=saturate(0.5+0.5*(b-a)/k); return lerp(b,a,h)-k*h*(1-h);
}
float GraphCombineDistance(float a,float b,float smoothness,int mode)
{
    if(mode==1) return -GraphSmoothUnion(-a,-b,smoothness);
    if(mode==2) return -GraphSmoothUnion(-a,b,smoothness);
    return GraphSmoothUnion(a,b,smoothness);
}
float2 GraphPolar(float2 uv,float2 center,float angle,int mode)
{
    if(mode==0) { float2 p=uv-center; return float2(frac(GraphAngle(p)/6.28318530718-angle),length(p)*2); }
    return center+GraphDirection((uv.x+angle)*360)*(uv.y*0.5);
}
float4 GraphRepeat(float2 p) { return float4(frac(p),floor(p)); }
float2 GraphMirror(float2 uv,float2 center,int axes)
{
    float2 p=uv-center; if(axes!=1) p.x=abs(p.x); if(axes!=0) p.y=abs(p.y); return center+p;
}
float2 GraphKaleidoscope(float2 uv,float2 center,float sectors,float angle)
{
    float2 p=uv-center; float sector=6.28318530718/clamp(round(sectors),1.0,128.0);
    float a=GraphAngle(p)-radians(angle); a=abs(frac(a/sector+0.5)-0.5)*sector+radians(angle);
    return center+length(p)*float2(cos(a),sin(a));
}
float GraphRadialFalloff(float distance,float radius)
{
    float f=saturate(1-distance/max(radius,1e-7)); return f*f*(3-2*f);
}
float2 GraphRadialWarp(float2 uv,float2 center,float strength,float radius,int mode)
{
    if(strength==0 || radius<=0) return uv;
    float2 p=uv-center; float falloff=GraphRadialFalloff(length(p),radius);
    if(mode==0) return center+GraphRotatePoint(p,strength*falloff*360);
    return center+p*exp2(clamp(-strength*falloff,-32.0,32.0));
}
float2 GraphWaveWarp(float2 uv,float strength,float frequency,float direction,float phase)
{
    if(strength==0) return uv; float2 axis=GraphDirection(direction);
    float t=frac(frac(dot(uv,float2(-axis.y,axis.x))*frequency)+frac(phase));
    return uv+axis*(strength*sin(t*6.28318530718));
}
float4 GraphFlowMapUV(float2 uv, float2 flow, float2 strengthUV, float phase)
{
    float a = frac(phase);
    float b = frac(a + 0.5);
    float2 displacement = flow * strengthUV;
    return float4(uv - displacement * (a - 0.5), uv - displacement * (b - 0.5));
}

float GraphFlowMapBlend(float phase)
{
    // The resetting sample has zero weight and zero weight slope at both seams.
    float blend = abs(2.0 * frac(phase) - 1.0);
    return blend * blend * (3.0 - 2.0 * blend);
}

float2 GraphRipple(float2 uv,float2 center,float strength,float frequency,float radius,float phase)
{
    if(strength==0 || radius<=0) return uv;
    float2 p=uv-center; float r=length(p);
    if(r<=1e-7) return uv;
    float core=smoothstep(0,max(0.25/max(abs(frequency),1e-4),1e-7),r);
    float wave=sin(6.28318530718*frac(frac(r*frequency)-frac(phase)))*strength*core*GraphRadialFalloff(r,radius);
    return uv+(p/r)*wave;
}

float GraphTruchetDistance(float2 uv,float2 scale,float width,float seed,int shape)
{
    float2 p=uv*scale, cell=floor(p), f=frac(p);
    if(GraphRandom(cell,seed)<0.5) f.x=1-f.x;
    float distance=shape==0 ? min(abs(length(f)-0.5),abs(length(f-1)-0.5)) :
        min(abs(f.x+f.y-0.5),abs(f.x+f.y-1.5))*0.7071067811865475;
    return distance-max(width,0)*0.5;
}
