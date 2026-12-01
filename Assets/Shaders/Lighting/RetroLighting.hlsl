#ifndef PROJETOPSX_RETRO_LIGHTING_INCLUDED
#define PROJETOPSX_RETRO_LIGHTING_INCLUDED

// Iluminacao retro do Projeto PSX. Dados enviados por RetroLightSystem.cs.
// A queda por distancia tem um espelho em RetroLightMath.cs: mantenha as duas iguais.

#define RETRO_MAX_LIGHTS 32

float4 _RetroLightPosition[RETRO_MAX_LIGHTS];  // xyz posicao, w 1/alcance
float4 _RetroLightColor[RETRO_MAX_LIGHTS];     // rgb cor * intensidade (linear), w nucleo (0..0.95)
float4 _RetroLightDirection[RETRO_MAX_LIGHTS]; // xyz direcao do Spot, w cos(externo) ou -2 em Point
float4 _RetroLightShape[RETRO_MAX_LIGHTS];     // x 1/(cosInt - cosExt), y expoente, z faixas, w wrap
float4 _RetroLightFacet[RETRO_MAX_LIGHTS];     // x lados; y luz exclusiva; z visibilidade da exclusao
float _RetroLightCount;

float4 _RetroAmbientSky;     // rgb linear
float4 _RetroAmbientGround;  // rgb linear
float4 _RetroLightingGlobal; // x modo forcado + 1 (0 = material), y grade forcada, z niveis de cor, w dither

// Resposta gradual a luz recebida; evita saturar bruscamente ao atingir 1.
float RetroLightResponse(float intensity)
{
    return 1.0 - exp(-max(0.0, intensity));
}

float RetroReactiveGlowResponse(float brightness, float threshold, float mode)
{
    float response = saturate(brightness / max(threshold, 0.01)) * RetroLightResponse(brightness);
    return mode > 1.5 ? 1.0 - response : response;
}

float RetroExclusiveMask(int index, float normalizedDistance, float cone)
{
    return _RetroLightFacet[index].y * _RetroLightFacet[index].z * cone *
        (1.0 - smoothstep(0.95, 1.0, normalizedDistance));
}

// Luz local para efeitos sem normal de superficie, usando as mesmas luzes selecionadas para a camera.
float3 RetroWeatherLights(float3 positionWS, int maxLights)
{
    float3 total = 0;
    float3 exclusive = 0;
    float exclusiveMask = 0;
    int count = min((int)_RetroLightCount, clamp(maxLights, 0, RETRO_MAX_LIGHTS));
    UNITY_LOOP for (int i = 0; i < count; i++)
    {
        float3 toLight = _RetroLightPosition[i].xyz - positionWS;
        float distanceSq = dot(toLight, toLight);
        float distanceToLight = sqrt(distanceSq);
        float normalizedDistance = distanceToLight * _RetroLightPosition[i].w;
        float4 shape = _RetroLightShape[i];
        if (shape.z >= 1.0)
        {
            float2 flatOffset = toLight.xz;
            float sector = 6.28318530718 / max(3.0, _RetroLightFacet[i].x);
            float angle = atan2(flatOffset.y, flatOffset.x);
            float polygonDistance = length(flatOffset) * cos(angle - round(angle / sector) * sector);
            normalizedDistance = length(float2(polygonDistance, toLight.y)) * _RetroLightPosition[i].w;
        }
        if (normalizedDistance >= 1.0) continue;
        float4 color = _RetroLightColor[i];
        float t = saturate((normalizedDistance - color.w) / max(1.0 - color.w, 1e-4));
        float attenuation = pow(1.0 - t, shape.y);
        float4 direction = _RetroLightDirection[i];
        float coneMask = 1.0;
        if (direction.w > -1.5)
        {
            float3 lightDir = toLight * rsqrt(max(distanceSq, 1e-6));
            float cone = saturate((dot(direction.xyz, -lightDir) - direction.w) * shape.x);
            coneMask = cone * cone * (3.0 - 2.0 * cone);
            attenuation *= coneMask;
        }
        if (shape.z >= 1.0)
            attenuation = max(0.0, ceil(attenuation * shape.z - 1e-3)) / shape.z;
        if (_RetroLightFacet[i].y > 0.5)
        {
            exclusive += color.rgb * attenuation;
            exclusiveMask = max(exclusiveMask, RetroExclusiveMask(i, normalizedDistance, coneMask));
        }
        else
            total += color.rgb * attenuation;
    }
    return total * (1.0 - saturate(exclusiveMask)) + exclusive;
}

float3 RetroWeatherLights(float3 positionWS)
{
    return RetroWeatherLights(positionWS, RETRO_MAX_LIGHTS);
}

// 0 = Vertex, 1 = Grid, 2 = Pixel
float RetroResolveLightingMode(float materialMode, float materialOverride, float rendererOverride)
{
    if (rendererOverride > 0.5)
        return rendererOverride - 1.0;
    if (materialOverride > 0.5)
        return materialOverride - 1.0;
    return _RetroLightingGlobal.x > 0.5 ? _RetroLightingGlobal.x - 1.0 : materialMode;
}

float RetroResolveGridSize(float materialGrid)
{
    return max(0.01, _RetroLightingGlobal.y > 0.0 ? _RetroLightingGlobal.y : materialGrid);
}

// Amostra a luz no centro de uma celula de mundo: luz em "texels" grandes, independente da malha.
float3 RetroSnapToGrid(float3 positionWS, float3 normalWS, float cellSize)
{
    float3 shifted = positionWS + normalWS * (cellSize * 0.5);
    return (floor(shifted / cellSize) + 0.5) * cellSize;
}

half3 RetroAmbient(half3 normalWS)
{
    half up = normalWS.y * 0.5 + 0.5;
    return lerp(_RetroAmbientGround.rgb, _RetroAmbientSky.rgb, up);
}

half3 RetroMainLight(half3 normalWS)
{
    // Luz direcional principal da URP (sol/lua), opcional. Sem luz direcional a cor e zero.
    Light mainLight = GetMainLight();
    return mainLight.color * (saturate(dot(normalWS, mainLight.direction)) * mainLight.distanceAttenuation);
}

half RetroSpecular(half3 normalWS, half3 lightDir, half3 viewDir, half exponent)
{
    half3 halfway = SafeNormalize(lightDir + viewDir);
    return pow(saturate(dot(normalWS, halfway)), exponent) * saturate(dot(normalWS, lightDir));
}

half3 RetroLocalLights(float3 positionWS, half3 normalWS, half3 viewDir, half exponent, out half3 specular)
{
    half3 total = 0;
    specular = 0;
    half3 exclusive = 0;
    half3 exclusiveSpecular = 0;
    float exclusiveMask = 0;
    int count = (int)_RetroLightCount;
    UNITY_LOOP
    for (int i = 0; i < count; i++)
    {
        float4 position = _RetroLightPosition[i];
        float3 toLight = position.xyz - positionWS;
        float distanceSq = dot(toLight, toLight);
        float normalizedDistance;
        if (_RetroLightShape[i].z >= 1.0)
        {
            float2 flatOffset = toLight.xz;
            float flatDistance = length(flatOffset);
            float sides = max(3.0, _RetroLightFacet[i].x);
            float sector = 6.28318530718 / sides;
            float angle = atan2(flatOffset.y, flatOffset.x);
            float centeredAngle = angle - round(angle / sector) * sector;
            float polygonDistance = flatDistance * cos(centeredAngle);
            normalizedDistance = length(float2(polygonDistance, toLight.y)) * position.w;
        }
        else
        {
            normalizedDistance = sqrt(distanceSq) * position.w;
        }
        if (normalizedDistance >= 1.0)
            continue;

        float4 color = _RetroLightColor[i];
        float4 shape = _RetroLightShape[i];
        float4 direction = _RetroLightDirection[i];
        float3 lightDir = toLight * rsqrt(max(distanceSq, 1e-6));

        // Queda linear ate o alcance (sem inverso-quadrado), moldada pelo nucleo e pelo expoente.
        float t = saturate((normalizedDistance - color.w) / max(1.0 - color.w, 1e-4));
        float attenuation = pow(1.0 - t, shape.y);

        float coneMask = 1.0;
        if (direction.w > -1.5)
        {
            float cone = saturate((dot(direction.xyz, -lightDir) - direction.w) * shape.x);
            coneMask = cone * cone * (3.0 - 2.0 * cone);
            attenuation *= coneMask;
        }

        if (shape.z >= 1.0)
            attenuation = max(0.0, ceil(attenuation * shape.z - 1e-3)) / shape.z;

        float wrap = shape.w;
        float diffuse = saturate((dot(normalWS, lightDir) + wrap) / (1.0 + wrap));
        half3 contribution = color.rgb * (attenuation * diffuse);
        half3 highlight = exponent > 0.0
            ? color.rgb * (attenuation * RetroSpecular(normalWS, lightDir, viewDir, exponent)) : 0;
        if (_RetroLightFacet[i].y > 0.5)
        {
            exclusive += contribution;
            exclusiveSpecular += highlight;
            exclusiveMask = max(exclusiveMask, RetroExclusiveMask(i, normalizedDistance, coneMask));
        }
        else
        {
            total += contribution;
            specular += highlight;
        }
    }
    specular = specular * (1.0 - saturate(exclusiveMask)) + exclusiveSpecular;
    return total * (1.0 - saturate(exclusiveMask)) + exclusive;
}

half3 RetroLocalLights(float3 positionWS, half3 normalWS)
{
    half3 unusedSpecular;
    return RetroLocalLights(positionWS, normalWS, half3(0, 0, 1), 0, unusedSpecular);
}

// Reducao de cor com dither ordenado 4x4, como a saida de 15/16 bits do PS1/PS2.
half3 RetroQuantize(half3 color, float2 pixelPosition)
{
    float levels = _RetroLightingGlobal.z;
    if (levels < 2.0)
        return color;

    static const float bayer[16] =
    {
         0.0,  8.0,  2.0, 10.0,
        12.0,  4.0, 14.0,  6.0,
         3.0, 11.0,  1.0,  9.0,
        15.0,  7.0, 13.0,  5.0
    };
    uint2 cell = uint2(pixelPosition) & 3u;
    float threshold = (bayer[cell.y * 4u + cell.x] + 0.5) / 16.0 - 0.5;

    half3 clamped = saturate(color);
    half3 gammaColor = LinearToSRGB(clamped);
    float steps = levels - 1.0;
    gammaColor = floor(gammaColor * steps + 0.5 + threshold * _RetroLightingGlobal.w) / steps;
    return SRGBToLinear(saturate(gammaColor)) + (color - clamped);
}

#endif
