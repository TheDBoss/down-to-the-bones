// Estilo H: textura projetada pelo mundo (triplanar: chão em cima, parede dos lados), hachura em nanquim
// onde a luz cai, e contorno. Usado pelo DTB/InkLit (cópia do Lit da URP com o fragmento trocado).
#ifndef DTB_INK_COMMON
#define DTB_INK_COMMON

TEXTURE2D(_WallTex); SAMPLER(sampler_WallTex);
TEXTURE2D(_FloorTex); SAMPLER(sampler_FloorTex);
float _Triplanar;
float _TriScale;
float _HatchStrength;
float _HatchScale;
float _HatchStart;
half4 _InkColor;

half3 InkTriplanar(float3 posWS, float3 nWS)
{
    float3 w = pow(abs(nWS), 6.0);
    w /= (w.x + w.y + w.z + 1e-4);
    float3 p = posWS * _TriScale;
    half3 x = SAMPLE_TEXTURE2D(_WallTex, sampler_WallTex, p.zy).rgb;
    half3 z = SAMPLE_TEXTURE2D(_WallTex, sampler_WallTex, p.xy).rgb;
    half3 y = SAMPLE_TEXTURE2D(_FloorTex, sampler_FloorTex, p.xz).rgb;
    // Topo de parede e de pilar (acima do chão): pedra da parede, bem mais escura, para a sala ter borda legível.
    half top = saturate((posWS.y - 0.3) * 4.0);
    y = lerp(y, SAMPLE_TEXTURE2D(_WallTex, sampler_WallTex, p.xz).rgb * 0.35, top);
    // Pé da parede: o chão escurece encostado nela (sujeira e sombra de contato).
    x *= lerp(0.55, 1.0, saturate(posWS.y * 0.8));
    z *= lerp(0.55, 1.0, saturate(posWS.y * 0.8));
    return x * w.x + y * w.y + z * w.z;
}

// Linhas de hachura na tela: uma direção na meia-sombra, cruzada na sombra funda.
half InkHatch(float2 screenPx, half light)
{
    float s = _HatchScale;
    float l1 = abs(frac((screenPx.x + screenPx.y) / s) - 0.5) * 2.0;
    float l2 = abs(frac((screenPx.x - screenPx.y) / s) - 0.5) * 2.0;
    half dark1 = saturate((_HatchStart - light) / max(_HatchStart, 1e-3));
    half dark2 = saturate((_HatchStart * 0.45 - light) / max(_HatchStart * 0.45, 1e-3));
    half h1 = step(l1, dark1 * 0.55);
    half h2 = step(l2, dark2 * 0.55);
    return saturate(h1 + h2);
}

void InkFragment(Varyings input, out half4 outColor : SV_Target0)
{
    UNITY_SETUP_INSTANCE_ID(input);
    SurfaceData surfaceData;
    InitializeStandardLitSurfaceData(input.uv, surfaceData);
    if (_Triplanar > 0.5)
        surfaceData.albedo = InkTriplanar(input.positionWS, normalize(input.normalWS)) * _BaseColor.rgb;

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    InitializeBakedGIData(input, inputData);

    URP_LIGHT_ACCUM4 color = UniversalFragmentPBR(inputData, surfaceData,
        IsSpecularSetup(), UseSpecularHighlights(), UseAlphaPremultiply(),
        false, ReceiveShadows(), false, UseEnvironmentReflections());

    // Quanto de luz chegou (cor final dividida pela cor da superfície).
    half3 alb = max(surfaceData.albedo, 0.04);
    half light = dot(color.rgb / alb, half3(0.333, 0.333, 0.333));
    half hatch = InkHatch(input.positionCS.xy, light) * _HatchStrength;
    color.rgb = lerp(color.rgb, _InkColor.rgb, hatch);

    color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, input.positionCS));
    color.a = 1;
    outColor = color;
}
#endif
