Shader "InvestigationGame/Cinematic Swirl"
{
    Properties
    {
        [PerRendererData] _MainTex ("Movie", 2D) = "white" {}
        _Twist ("Transition", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Twist;
            struct Attributes { float4 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv - .5) * float2(1.7777778, 1);
                float r = length(p);
                float angle = _Twist * 7.0 * saturate(1.0 - r * .7);
                float s = sin(angle), c = cos(angle);
                float2 q = float2(c*p.x-s*p.y, s*p.x+c*p.y);
                q *= lerp(1.0, .18, _Twist);
                float2 uv = q / float2(1.7777778, 1) + .5;
                half4 color = tex2D(_MainTex, saturate(uv)) * i.color;
                color.rgb *= 1.0 - .65 * _Twist;
                return color;
            }
            ENDHLSL
        }
    }
}
