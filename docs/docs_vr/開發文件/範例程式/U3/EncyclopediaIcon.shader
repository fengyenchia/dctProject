Shader "AudioBugs/UI/EncyclopediaIcon"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Saturation ("Saturation", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            sampler2D _MainTex;
            fixed _Saturation;
            Output vert(Input i)
            {
                Output o;
                o.position = UnityObjectToClipPos(i.vertex);
                o.color = i.color;
                o.uv = i.uv;
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                fixed grey = dot(tex.rgb, fixed3(.2126, .7152, .0722));
                tex.rgb = lerp(grey.xxx, tex.rgb, _Saturation);
                return tex * i.color;
            }
            ENDCG
        }
    }
}
