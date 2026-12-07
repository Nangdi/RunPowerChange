using UnityEngine;

// 송전·판매 계산 결과 1건.
public struct SaleResult
{
    public string voltageId;
    public string voltageLabel;
    // 판매 환산 발전량 (Wh): 평균 출력으로 saleScaleMinutes 동안 달렸을 때
    public float sentWh;
    // 송전 중 손실 (Wh)
    public float lossWh;
    // 도착 전력 (Wh)
    public float arrivedWh;
    // 설비 비용 차감 전 금액 (원)
    public float grossWon;
    // 승압·강압 설비 비용 (원)
    public float facilityCostWon;
    // 최종 판매금액 (원, 0 이상)
    public float saleWon;
}

// 체험용 환산 계산. 실제 발전·송전 값이 아니라 Setting.json 의 임시 계수로 계산한다.
//
// 속도(km/h) ─wattPerKmh, MaxWatt→ 환산 발전출력(W) ─saleScaleMinutes→ 환산 발전량(Wh)
//   ─전압 lossRate→ 도착 전력(Wh) ─wonPerKWh→ 금액 ─facilityCostWon 차감→ 판매금액(원)
public static class PowerModel
{
    // 속도(km/h) → 환산 발전출력(W)
    public static float WattFromSpeed(float speedKmh, GameDynamicData cfg)
    {
        return Mathf.Clamp(speedKmh * cfg.wattPerKmh, 0f, cfg.MaxWatt);
    }

    // 달린 거리(m) → 발전량(Wh). 발전량은 무조건 거리로만 정한다 (같은 위치면 같은 발전량, 앞선 사람이 발전량도 많거나 같음).
    // 속도 × wattPerKmh 를 시간으로 적산하던 방식은 표시 속도(평활·따라잡기)와 실제 거리가 어긋나고
    // 최고 출력 제한(MaxWatt)으로 순간 초과분이 잘려, 뒤에 있는 사람이 발전량으로 이기는 경우가 생겼다.
    // 거리 d(m)를 t초에 달렸으면 평균 속도 = d/t×3.6 km/h, 발전량 = wattPerKmh × 평균속도 × t/3600 = wattPerKmh × d / 1000.
    // 상한: 체험 시간 내내 최고 출력(MaxWatt)을 낸 값 (게이지가 100%를 넘지 않게. 이것도 거리만의 함수라 순서는 뒤집히지 않는다).
    public static float EnergyFromDistance(float distanceM, GameDynamicData cfg)
    {
        float wh = Mathf.Max(0f, distanceM) * Mathf.Max(0f, cfg.wattPerKmh) / 1000f;
        float cap = cfg.MaxWatt * Mathf.Max(1f, cfg.runSeconds) / 3600f;
        return Mathf.Min(wh, cap);
    }

    // 출력(W)으로 saleScaleMinutes 동안 달렸을 때의 발전량(Wh)
    public static float ScaledWh(float watt, GameDynamicData cfg)
    {
        return Mathf.Max(0f, watt) * Mathf.Max(0f, cfg.saleScaleMinutes) / 60f;
    }

    // 시안의 "누적 환산 발전량"(Wh). 지금까지 만든 실제 발전량을 (saleScaleMinutes / 체험 시간) 배로 늘린 값이다.
    // 달리는 동안 0에서 시작해 늘어나고, 체험 시간이 끝나는 순간 ScaledWh(평균 출력) = Sell 의 sentWh 와 같아진다.
    public static float ScaledEnergyWh(float energyWh, GameDynamicData cfg)
    {
        float duration = Mathf.Max(1f, cfg.runSeconds);
        return Mathf.Max(0f, energyWh) * Mathf.Max(0f, cfg.saleScaleMinutes) * 60f / duration;
    }

    // 체험 중 평균 출력(W) = 누적 발전량 / 경과 시간
    public static float AverageWatt(float energyWh, float seconds)
    {
        return seconds > 0f ? energyWh * 3600f / seconds : 0f;
    }

    public static VoltageOption GetVoltage(GameDynamicData cfg, int index)
    {
        if (cfg.voltages == null || index < 0 || index >= cfg.voltages.Count) return null;
        return cfg.voltages[index];
    }

    // 평균 출력과 선택한 전압으로 송전·판매 결과를 계산한다.
    public static SaleResult Sell(float averageWatt, VoltageOption voltage, GameDynamicData cfg)
    {
        voltage ??= new VoltageOption();
        float loss = Mathf.Clamp01(voltage.lossRate);

        var r = new SaleResult
        {
            voltageId = voltage.id,
            voltageLabel = voltage.label,
            sentWh = ScaledWh(averageWatt, cfg),
        };
        r.lossWh = r.sentWh * loss;
        r.arrivedWh = r.sentWh - r.lossWh;
        r.grossWon = r.arrivedWh / 1000f * Mathf.Max(0f, cfg.wonPerKWh);
        r.facilityCostWon = Mathf.Max(0f, voltage.facilityCostWon);
        r.saleWon = Mathf.Max(0f, r.grossWon - r.facilityCostWon);
        return r;
    }
}
