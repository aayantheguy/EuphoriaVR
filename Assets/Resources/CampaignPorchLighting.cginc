// Analytic static porch occlusion, independent of stereo shadow-map sampling.
// The rectangle is the roof footprint, not a screen-space decal. Its shadow follows the sun.
#ifndef EUPHORIA_CAMP_PORCH_INCLUDED
#define EUPHORIA_CAMP_PORCH_INCLUDED
float4 _CampaignPorch; // centre x/z, half width/depth
float4 _CampaignPorchInfo; // roof height, enabled, facade z, strength
inline half CampPorchSunVisibility(float3 world,float3 sunDir){
    if(_CampaignPorchInfo.y<.5||world.y>=_CampaignPorchInfo.x||sunDir.y<.1)return 1;
    float distanceToRoof=(_CampaignPorchInfo.x-world.y)/max(.1,sunDir.y);
    float2 hit=world.xz+sunDir.xz*distanceToRoof;
    float2 edge=abs(hit-_CampaignPorch.xy)-_CampaignPorch.zw;
    float softness=.065+distanceToRoof*.045;
    half cover=(1-smoothstep(-softness,softness,max(edge.x,edge.y)));
    return 1-cover*_CampaignPorchInfo.w;
}
// Small, localized recess shading around front casing and sill bands, not a global exposure change.
inline half CampFacadeOcclusion(float3 world,float3 normal){
    if(_CampaignPorchInfo.y<.5)return 1;
    float nearFront=1-smoothstep(.13,.36,abs(world.z-_CampaignPorchInfo.z));
    float frontFacing=saturate(-normal.z*2);
    float x=abs(world.x);
    float y=world.y;
    float windowBand=(1-smoothstep(.44,.66,abs(x-1.86)))*(1-smoothstep(.46,.66,abs(y-1.34)));
    float windowEdge=max(1-smoothstep(.025,.12,abs(abs(x-1.86)-.47)),1-smoothstep(.025,.12,abs(abs(y-1.34)-.49)));
    float jamb=(1-smoothstep(.025,.16,abs(x-.97)))*(1-smoothstep(2.12,2.35,y));
    float beam=(1-smoothstep(.04,.23,abs(y-2.47)))*(1-smoothstep(2.65,2.9,x));
    return 1-nearFront*frontFacing*saturate(max(windowBand*windowEdge,max(jamb,beam)))*.19;
}
#endif
