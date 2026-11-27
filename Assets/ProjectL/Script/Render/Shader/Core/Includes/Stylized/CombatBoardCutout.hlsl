#ifndef PROJECTL_COMBAT_BOARD_CUTOUT_INCLUDED
#define PROJECTL_COMBAT_BOARD_CUTOUT_INCLUDED

// 배경 인스턴스의 머티리얼이 보관하는 타일 로컬 공간과 경계입니다.
float4x4 _CombatWorldToTiles;
float4 _CombatTilesMin;
float4 _CombatTilesMax;

void ClipCombatBoardOccluder(float4 pixel)
{
    float depth = pixel.z;
#if !UNITY_REVERSED_Z
    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
#endif
    float2 uv = pixel.xy / GetScaledScreenParams().xy;
    float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
    float3 origin = mul(_CombatWorldToTiles, float4(world, 1)).xyz;
    float3 direction = mul((float3x3)_CombatWorldToTiles, -GetWorldSpaceNormalizeViewDir(world));
    // 프랍 픽셀에서 카메라 반대쪽으로 나아가는 광선과 타일 경계의 교차 구간입니다.
    bool3 parallel = abs(direction) < 1e-7;
    if ((parallel.x && (origin.x < _CombatTilesMin.x || origin.x > _CombatTilesMax.x)) ||
        (parallel.y && (origin.y < _CombatTilesMin.y || origin.y > _CombatTilesMax.y)) ||
        (parallel.z && (origin.z < _CombatTilesMin.z || origin.z > _CombatTilesMax.z))) return;
    float3 reciprocal = rcp(float3(parallel.x ? 1 : direction.x,
                                   parallel.y ? 1 : direction.y,
                                   parallel.z ? 1 : direction.z));
    float3 a = (_CombatTilesMin.xyz - origin) * reciprocal;
    float3 b = (_CombatTilesMax.xyz - origin) * reciprocal;
    float3 enter = min(a, b);
    float3 leave = max(a, b);
    float first = max(0.0, max(parallel.x ? -1e20 : enter.x,
        max(parallel.y ? -1e20 : enter.y, parallel.z ? -1e20 : enter.z)));
    float last = min(parallel.x ? 1e20 : leave.x,
        min(parallel.y ? 1e20 : leave.y, parallel.z ? 1e20 : leave.z));
    if (last > first) discard;
}
#endif
