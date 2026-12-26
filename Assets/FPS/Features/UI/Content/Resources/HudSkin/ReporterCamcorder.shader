Shader "FPS/ReporterCamcorder"
{
    Properties
    {
        [PerRendererData] _MainTex ("Recorder reference", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                float _Seconds = _Time.y;
                // Signal loss is the overlay tint alpha, animated on the Timeline (1 = clear, 0 = lost).
                float _Cut = 1 - i.color.a;
                float2 uv = i.uv;
                // Preserve the optical bloom around the supplied reticle, removing only the black backing.
                half3 ink = tex2D(_MainTex, uv).rgb;
                float frame = floor(_Seconds * 25);
                float2 offset = frac(float2(.173, .391) * frame);
                half3 noise = tex2D(_MainTex, .22 + .56 * frac(uv * 1.8 + offset)).rgb;
                half luma = max(max(ink.r, ink.g), ink.b);
                half dotMask = 1 - smoothstep(.013, .016, length((uv - float2(.095,.875)) * float2(1,.5625)));
                half rec = 1 - dotMask * .82 * step(.65, frac(_Seconds));
                half scan = .5 + .5 * sin(uv.y * 2262 + frame * .15);
                half shade = .035 + scan * .035 + .14 * pow(saturate(length(uv - .5) * 1.5), 4);
                half alpha = lerp(shade, 1, smoothstep(.016, .82, luma) * rec);
                half3 color = ink * rec + noise * 1.15;
                return half4(lerp(color, noise * .25, _Cut), lerp(alpha, 1, _Cut));
            }
            ENDCG
        }
    }
}
