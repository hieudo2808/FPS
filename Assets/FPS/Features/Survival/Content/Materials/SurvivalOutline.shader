Shader "FPS/Survival/InteractionOutline"
{
    Properties
    {
        _OutlineColor ("Outline", Color) = (0.8,0.65,0.3,1)
        _Width ("World Width", Range(0.001,0.02)) = 0.003
    }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }
        CGINCLUDE
        #include "UnityCG.cginc"
        float4 maskVertex(appdata_base v) : SV_POSITION { return UnityObjectToClipPos(v.vertex); }
        fixed4 maskFragment() : SV_Target { return 0; }
        ENDCG

        // Mask the original surface so the expanded shell only colors the silhouette.
        Pass
        {
            Cull Back
            ZWrite Off
            ZTest LEqual
            ColorMask 0
            Offset -1, -1
            Stencil { Ref 1 ReadMask 1 WriteMask 1 Comp Always Pass Replace }
            CGPROGRAM
            #pragma vertex maskVertex
            #pragma fragment maskFragment
            ENDCG
        }

        Pass
        {
            Cull Front
            ZWrite Off
            ZTest LEqual
            Stencil { Ref 1 ReadMask 1 Comp NotEqual }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 _OutlineColor;
            float _Width;
            float4 vert(appdata_base v) : SV_POSITION
            {
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                world += UnityObjectToWorldNormal(v.normal) * _Width;
                return mul(UNITY_MATRIX_VP, float4(world, 1));
            }
            fixed4 frag() : SV_Target { return _OutlineColor; }
            ENDCG
        }

        Pass
        {
            Cull Back
            ZWrite Off
            ZTest LEqual
            ColorMask 0
            Offset -1, -1
            Stencil { WriteMask 1 Comp Always Pass Zero }
            CGPROGRAM
            #pragma vertex maskVertex
            #pragma fragment maskFragment
            ENDCG
        }
    }
}
