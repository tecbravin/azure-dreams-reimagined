#ifndef AZURE_TOWN_NATURAL_SURFACE_INCLUDED
#define AZURE_TOWN_NATURAL_SURFACE_INCLUDED
 float NaturalHash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
 float NaturalNoise(float2 p)
 {
  float2 cell=floor(p), f=frac(p);f=f*f*(3-2*f);
  return lerp(lerp(NaturalHash(cell),NaturalHash(cell+float2(1,0)),f.x),
   lerp(NaturalHash(cell+float2(0,1)),NaturalHash(cell+1),f.x),f.y);
 }
 float3 NaturalSurface(float3 color, float3 normal, float3 world, float2 uv, float kind, float3 painted)
 {
  float light = .72 + .38*saturate(dot(normalize(normal),normalize(float3(-.5,1,-.35))));
  if (kind > 2.5)
  {
   float grain=NaturalHash(floor(uv*float2(140,100)));
   float stain=NaturalNoise(uv*float2(8,5));
   float edge=smoothstep(0,.12,min(min(uv.x,1-uv.x),min(uv.y,1-uv.y)));
   color*=lerp(.70,1,edge)*( .92+.10*grain);
   color*=lerp(.78,1,smoothstep(.22,.65,stain));
  }
  else if (kind > 1.5 || kind < .5)
  {
   float2 p=kind>1.5 ? uv*float2(5,70) : float2(uv.x*70,uv.y*5);
   float grain=NaturalNoise(p+NaturalNoise(p*.13)*2);
   float crack=(1-smoothstep(.14,.22,grain))*NaturalNoise(p*.33);
   color*=.85+.28*grain;
   color*=1-.36*crack;
   color+=.025*smoothstep(.94,1,NaturalHash(floor(p*3)));
  }
  else
  {
   // The solid crown uses the painted leaf clusters as detail, without alpha cards.
   color*=lerp(.78,1.3,saturate(painted.g*2));
   color=lerp(color,color*float3(.92,1.05,.87),.3);
  }
  return color*light;
 }

#endif
