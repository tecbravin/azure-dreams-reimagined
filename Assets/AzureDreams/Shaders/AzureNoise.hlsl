#ifndef AZURE_NOISE_INCLUDED
#define AZURE_NOISE_INCLUDED
// Smooth value noise read from a small table instead of computing four hashes per call and per pixel.
// AzureNoiseTable.cs fills the 256x256 table with the same two hashes the shaders used to compute, so
// the patterns are the same ones: r = AzureCloudHash, g = TownGroundHash, at whole numbers 0..255.
// It repeats every 256 cells (the texture wraps). Without the table (Editor previews) it reads grey: 0.5.
#ifdef UNITY_CG_INCLUDED
sampler2D _AzureNoiseTable;
#define AZURE_NOISE_TAP(at) tex2Dlod(_AzureNoiseTable, float4(at, 0, 0))
#else
TEXTURE2D(_AzureNoiseTable); SAMPLER(sampler_AzureNoiseTable);
#define AZURE_NOISE_TAP(at) SAMPLE_TEXTURE2D_LOD(_AzureNoiseTable, sampler_AzureNoiseTable, at, 0)
#endif
float2 AzureNoiseTap(float2 p)
{
    float2 i = floor(p), f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return AZURE_NOISE_TAP((i + f + 0.5) / 256.0).rg; // the bilinear filter blends the four corners
}
#endif
