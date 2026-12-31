#ifndef AZURE_CAPTURED_FACES_INCLUDED
#define AZURE_CAPTURED_FACES_INCLUDED
// The rooms, the town and its buildings are the PS1's own faces, and the PS1 never drew the back of a face. Here both
// sides are drawn (walls and furniture stay whole when the camera turns), so where two faces lie back to back on one
// plane, the back of one flickered through the front of the other. The face seen from behind now loses that tie: only its
// depth moves (some millimetres away from the eye), never its place on the screen.
// side: +1 when the mesh normals point to the drawn side, -1 when they point away from it, 0 = not a captured mesh.
float4 AzureYieldBack(float4 clip, float3 world, float3 normal, float side)
{
    float3 eye = _WorldSpaceCameraPos;
    if (side != 0 && unity_OrthoParams.w < .5 && dot(normal * side, eye - world) < 0)
        clip.z = dot(UNITY_MATRIX_VP[2], float4(eye + (world - eye) * 1.0005, 1.0)) * (1.0 / 1.0005); // same x, y and w
    return clip;
}
#endif
