// Vidro liquido: curva, dispersao, reflexo e brilho da borda.
// Portado do liquid-dom, de Andras Prifer (licenca MIT, ver AVISOS.md): https://github.com/AndrewPrifer/liquid-dom
// Compilar: fxc /T ps_3_0 /E main /O3 /Fo Glass.ps Glass.hlsl
sampler2D Input : register(s0);
sampler2D Back : register(s1);
float4 Shape : register(c0);   // largura, altura, canto, largura da borda curva (pixels)
float4 Map : register(c1);     // onde a peca comeca na imagem do fundo, e quanto cada pixel anda nela
float4 Lens : register(c2);    // profundidade, dispersao, sobra em cima e dos lados, sobra so em cima
float4 Tint : register(c3);
float4 Light : register(c4);   // forca do brilho, distancia do reflexo, opacidade geral, saturacao

float2 Bend(float3 normal, float ior, float height)
{
    float3 ray = refract(float3(0, 0, -1), normal, 1 / ior);
    return ray.xy / max(-ray.z, 0.0001) * height;
}

float3 At(float2 p) { return tex2Dlod(Back, float4(Map.xy + p * Map.zw, 0, 0)).rgb; }

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float2 p = uv * Shape.xy;
    // A sobra empurra as bordas para fora da peca: na barra do topo so a de baixo aparece.
    float2 size = Shape.xy + float2(2 * Lens.z, Lens.w);
    float2 half_ = size / 2;
    float2 c = p + Lens.zw - half_;
    float2 q = abs(c) - (half_ - Shape.z);
    float2 outer = max(q, 0);
    float d = length(outer) + min(max(q.x, q.y), 0) - Shape.z;
    float2 dir = q.x > 0 && q.y > 0 ? outer / max(length(outer), 0.0001) : (q.x > q.y ? float2(1, 0) : float2(0, 1));
    dir *= c < 0 ? -1 : 1;

    float u = 1 - saturate(-d / Shape.w);
    float high = sqrt(max(1 - u * u * u * u, 0.0001));
    float slope = min(2 * u * u * u / high, 2.2); // o original suaviza a inclinacao com um desfoque; aqui basta um teto
    float3 normal = normalize(float3(dir * slope, 1));
    float height = Lens.x + high * Shape.w;

    float3 bent = float3(
        At(p + Bend(normal, 1.5 + Lens.y, height)).r,
        At(p + Bend(normal, 1.5, height)).g,
        At(p + Bend(normal, 1.5 - Lens.y, height)).b);
    const float3 weights = float3(0.2126, 0.7152, 0.0722);
    bent = saturate(lerp(dot(bent, weights).xxx, bent, Light.w));
    float3 glass = lerp(bent, Tint.rgb, Tint.a);

    // O reflexo so aparece onde o fundo de fora e claro e o de dentro e escuro.
    float3 mirror = At(p + dir * Light.y);
    float blend = smoothstep(0.2, 0.85, dot(mirror, weights)) * (1 - smoothstep(0.35, 0.85, dot(bent, weights)));
    float rim = saturate(d + 2) ;
    float glow = dot(dir, float2(0.7071, -0.7071));
    glow = saturate(glow * glow);
    float shine = rim * (0.35 + 0.65 * glow);
    float3 color = lerp(glass, lerp(glass, mirror, blend), shine) + shine * Light.x;
    float inner = u * u * 0.10 * Light.x * 2; // claridade suave que entra pela borda
    float alpha = saturate(0.5 - d) * Light.z;
    return float4(saturate(color + inner) * alpha, alpha);
}
