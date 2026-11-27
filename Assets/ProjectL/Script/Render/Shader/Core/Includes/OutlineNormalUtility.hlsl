#ifndef PROJECTL_OUTLINE_NORMAL_UTILITY_INCLUDED
#define PROJECTL_OUTLINE_NORMAL_UTILITY_INCLUDED

// FBX 후처리가 UV3(TEXCOORD3)에 저장한 오브젝트 공간의 부호 있는 평균 노멀이다.
float3 ProjectLOutlineNormalOS(float3 averagedNormalOS, float3 normalOS)
{
    // UV3에 영벡터가 들어온 정점은 원래 노멀로 외곽선을 확장한다.
    float lengthSquared = dot(averagedNormalOS, averagedNormalOS);
    if (lengthSquared > 1e-10)
    {
        return averagedNormalOS * rsqrt(lengthSquared);
    }

    return SafeNormalize(normalOS);
}

// w=2인 메시만 스키닝 이후의 기저로 복원한다.
float3 ProjectLDecodeOutlineNormalOS(float4 encoded, float3 normalOS, float4 tangentOS)
{
    if (encoded.w != 2.0)
        return ProjectLOutlineNormalOS(encoded.xyz, normalOS);

    float3 n = SafeNormalize(normalOS);
    float3 t = tangentOS.xyz - n * dot(n, tangentOS.xyz);
    if (dot(t, t) < 1e-10)
        return n;
    t = normalize(t);
    float3 b = cross(n, t) * (tangentOS.w < 0.0 ? -1.0 : 1.0);
    return SafeNormalize(t * encoded.x + b * encoded.y + n * encoded.z);
}

#endif
