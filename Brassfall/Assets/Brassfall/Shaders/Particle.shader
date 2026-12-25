// Lit smoke and dust, and glowing flash and spark sprites, for HDRP. Reads the sun set by CombatEffects.
Shader "Brassfall/Particle"
{
    Properties
    {
        _MainTex("Sprite", 2D) = "white" {}
        [Toggle] _Glow("Glowing (adds light)", Float) = 0
        _Soft("Soft depth fade, metres", Float) = 0.25
    }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 metal vulkan
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST; float _Glow; float _Soft;
            CBUFFER_END
            float4 _FxSunDirection, _FxSunColor, _FxAmbient; float _FxGlow, _FxPeak; // brightness of a flash in nits, and the most it may be on the screen (1 = white)
            struct A { float3 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float depth : TEXCOORD1; };
            V Vert(A i)
            {
                V o; float3 w = TransformObjectToWorld(i.p); o.p = TransformWorldToHClip(w); o.c = i.c; o.uv = i.uv; o.depth = -TransformWorldToView(w).z; return o;
            }
            float4 Frag(V i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float scene = LinearEyeDepth(LoadCameraDepth(i.p.xy), _ZBufferParams);
                float fade = smoothstep(0.0, 1.0, saturate((scene - i.depth) / max(_Soft, 0.001))) * saturate((i.depth - 0.12) * 6.0);
                if (_Glow > 0.5) return float4(t.rgb * i.c.rgb * (i.c.a * fade * min(_FxGlow * GetCurrentExposureMultiplier(), _FxPeak)), 0);
                // Smoke: the sprite stores which way each part of the puff faces, so the sun shapes it.
                // Each card is turned by a random angle, so the stored direction is turned back to the screen first.
                float2 dx = ddx(i.uv), dy = ddy(i.uv), across = float2(dx.x, -dy.x), up = float2(dx.y, -dy.y); across /= max(length(across), 1e-7); up /= max(length(up), 1e-7);
                float2 stored = t.xy * 2 - 1; float3 n = float3(across * stored.x + up * stored.y, 0); n.z = sqrt(saturate(1 - dot(n.xy, n.xy)));
                float3 sunView = mul((float3x3)UNITY_MATRIX_V, _FxSunDirection.xyz);
                float facing = saturate(dot(n, sunView) * 0.5 + 0.5), through = pow(saturate(-sunView.z), 4) * (1 - t.a);
                float3 light = _FxSunColor.rgb * (facing * facing * 0.8 + through * 1.4) * lerp(0.55, 1, t.b) + _FxAmbient.rgb * t.b;
                float a = t.a * i.c.a * fade;
                // The eye is wide open in a dark room. Smoke lit for daylight must not glow there.
                light *= GetCurrentExposureMultiplier(); light *= min(1, _FxPeak * 0.14 / max(max(light.r, max(light.g, light.b)), 1e-4));
                return float4(i.c.rgb * light * a, a);
            }
            ENDHLSL
        }
    }
}
