Shader "UI/Mana Cost Outline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "UnityCG.cginc"

            struct VertexInput
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct FragmentInput
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;

            FragmentInput Vertex(VertexInput input)
            {
                FragmentInput output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 Fragment(FragmentInput input) : SV_Target
            {
                float2 radius = fwidth(input.uv) * 1.5;
                float2 axisX = float2(radius.x, 0);
                float2 axisY = float2(0, radius.y);
                float2 diagonalA = radius * 0.7071;
                float2 diagonalB = float2(diagonalA.x, -diagonalA.y);
                half around = max(tex2D(_MainTex, input.uv + axisX).a, tex2D(_MainTex, input.uv - axisX).a);
                around = max(around, max(tex2D(_MainTex, input.uv + axisY).a, tex2D(_MainTex, input.uv - axisY).a));
                around = max(around, max(tex2D(_MainTex, input.uv + diagonalA).a, tex2D(_MainTex, input.uv - diagonalA).a));
                around = max(around, max(tex2D(_MainTex, input.uv + diagonalB).a, tex2D(_MainTex, input.uv - diagonalB).a));
                half edge = saturate(around - tex2D(_MainTex, input.uv).a);
                return fixed4(input.color.rgb, input.color.a * edge);
            }
            ENDCG
        }
    }
}
