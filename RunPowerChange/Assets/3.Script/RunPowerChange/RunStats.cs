using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

// 관람 통계 (프로젝트별 연결). 쳇바퀴 체험자 1명의 체험 1회 = 세션 1개.
// 파일 형식·쓰기는 StatsRecorder(공통), 이 스크립트는 "언제 무엇을 적는지"와 통계 화면 숫자(IStatsReportBuilder)를 맡는다.
//
// persistentDataPath/Stats/YYYY-MM_sessions.csv : 체험 1회당 1줄 (열은 SessionColumns)
// 요약 파일만 쓴다 (동작 1건당 1줄인 events 파일은 만들지 않는다). 손잡이 놓음·전압 선택 같은 상호작용은 요약 줄의 횟수·값 열로 남긴다.
// 체험시작·참여하기 버튼 클릭 수는 적지 않는다 (필요 없음으로 정함).
// 각 열의 뜻은 SessionColumns 에 적고, 앱을 켤 때마다 Stats/README.txt 로 다시 쓴다 (열을 바꿔도 설명이 어긋나지 않게).
//
// 기록 시점: 체험자가 대기화면으로 돌아갈 때(랭킹 자동 닫힘, 전압 선택 무입력, 사용 안 함), 앱 종료 때 끝나지 않은 체험.
//   체험 중에는 메모리에만 모으고 끝날 때 요약 줄로 한 번에 쓴다.
// 운영자 화면(설정창·디버그 패널·통계 화면)의 조작은 여기로 오지 않는다 (세션 상태 변화만 본다).
public class RunStats : MonoBehaviour, IStatsReportBuilder
{
    public const string SessionsFile = "sessions";
    private const string ReadmeName = "README.txt";

    // 달리기 중 이 속도(km/h) 미만이면 "멈춤"으로 본다 (zero_speed_s)
    private const float StopSpeedKmh = 0.5f;

    #region 열 정의 (README 와 CSV 헤더가 같은 곳을 본다)

    private struct Column
    {
        public string name;
        public string meaning;
        public Column(string name, string meaning) { this.name = name; this.meaning = meaning; }
    }

    private static readonly Column[] SessionColumns =
    {
        new Column("date", "체험을 시작한 날짜 (yyyy-MM-dd)"),
        new Column("start_time", "체험시작(또는 참여하기)을 누른 시각 (HH:mm:ss)"),
        new Column("end_time", "대기화면으로 돌아간 시각 (HH:mm:ss)"),
        new Column("duration_s", "시작부터 대기화면 복귀까지 걸린 시간(초). 합류 대기·카운트다운·달리기·전압 선택·판매·랭킹 화면을 모두 포함"),
        new Column("session_id", "체험 번호 (시작 시각-쳇바퀴 번호, 예: 20261118-130411-1)"),
        new Column("round_id", "회차 번호 (회차가 열린 시각). 같이 달린 두 사람은 같은 값"),
        new Column("wheel_id", "쳇바퀴 번호: 1(왼쪽 파랑 레인, 사람) / 2(오른쪽 분홍 레인, 공룡)"),
        new Column("mode", "solo(혼자, 오늘 1위 기록과 달림) / duo(2인 경주). 카운트다운 전에 끝나면 빈칸"),
        new Column("end_reason", $"끝난 방식: {EndCompleted}(랭킹 화면까지 보고 끝남) / {EndIdleVoltage}(전압을 고르지 않고 무입력으로 복귀, 랭킹 기록 없음) / {EndAbortedBeforeRun}(달리기 전에 빠짐) / {EndDisabled}(설정창에서 그 쳇바퀴 화면을 사용 안 함으로 바꿈) / {EndAppQuit}(체험 중 앱 종료)"),
        new Column("run_s", "실제로 달린 시간(초). 설정 '발전 시간'과 같음. 달리기 전에 끝나면 빈칸 (아래 달리기 열도 같음)"),
        new Column("energy_wh", "달리는 동안 만든 발전량(Wh, 체험용 환산값)"),
        new Column("scaled_wh", "판매에 쓰는 환산 발전량(Wh) = 평균 출력으로 '판매 환산 시간(분)' 동안 달렸을 때"),
        new Column("distance_m", "달린 거리(m). 쳇바퀴 회전 신호 × 1회전 거리"),
        new Column("avg_speed_kmh", "평균 속도(km/h) = distance_m ÷ run_s × 3.6"),
        new Column("max_speed_kmh", "최고 속도(km/h, 화면 표시 속도 기준)"),
        new Column("avg_watt", "평균 출력(W, 체험용 환산값)"),
        new Column("grip_release_count", "달리는 중 손잡이를 놓은 횟수 (컨트롤러 FREE 신호. 놓으면 발전이 멈추고 경고가 뜸)"),
        new Column("grip_release_s", "달리는 중 손잡이를 놓고 있던 시간 합계(초)"),
        new Column("zero_speed_s", $"달리는 중 속도가 {StopSpeedKmh}km/h 미만이던 시간 합계(초). 크면 중간에 멈췄거나 포기한 것"),
        new Column("voltage_id", "고른 송전전압 id (Setting.json voltages[].id, 기본 low=낮은 전압 / high=높은 전압). 고르지 않았으면 빈칸"),
        new Column("voltage_choice_s", "전압 선택 화면이 뜬 뒤 고르기까지 걸린 시간(초). 고르지 않았으면 빈칸"),
        new Column("sale_won", "판매금액(원, 체험용 환산값). 고르지 않았으면 빈칸"),
    };

    private static List<string> Header(Column[] columns) => columns.Select(c => c.name).ToList();

    private static string BuildReadme()
    {
        var sb = new StringBuilder();
        sb.AppendLine("「달려라! 전력 챌린지」 관람 통계");
        sb.AppendLine("이 파일은 앱을 켤 때마다 다시 만들어집니다 (고쳐도 덮어써짐).");
        sb.AppendLine();
        sb.AppendLine("■ 공통");
        sb.AppendLine("- 파일 이름: YYYY-MM_<종류>.csv. 기록하는 순간의 달 기준으로 한 달마다 새 파일이 생깁니다.");
        sb.AppendLine("- 엑셀에서 바로 열 수 있습니다 (UTF-8 BOM). 첫 줄은 열 이름입니다. 숫자의 소수점은 마침표(.)입니다.");
        sb.AppendLine("- 쳇바퀴가 2대라 2인 경주면 한 회차에 2줄이 생깁니다. round_id 가 같으면 같이 달린 것입니다.");
        sb.AppendLine("- 엑셀로 파일을 열어 두면 잠겨서 그동안 기록이 빠질 수 있으니 복사해서 여세요.");
        sb.AppendLine("- 설정창·디버그 패널·통계 화면에서 한 조작은 넣지 않습니다.");
        sb.AppendLine("- 통계 화면: 운영자 화면(설정창이 뜨는 디스플레이) 좌측 상단을 2초 안에 5번 터치·클릭하면 최근 7일 요약이 열립니다.");
        sb.AppendLine();
        sb.AppendLine($"■ YYYY-MM_{SessionsFile}.csv");
        sb.AppendLine("체험자 1명의 체험 1회당 1줄. 체험자가 대기화면으로 돌아갈 때 기록합니다 (랭킹 자동 닫힘, 전압 미선택 무입력 복귀, 화면 사용 안 함). 앱이 꺼질 때 진행 중이던 체험도 씁니다.");
        foreach (Column c in SessionColumns)
            sb.AppendLine($"  - {c.name}: {c.meaning}");
        return sb.ToString();
    }

    #endregion


    // 끝난 방식 (end_reason)
    public const string EndCompleted = "completed";        // 랭킹 화면까지 보고 끝남
    public const string EndIdleVoltage = "idle_voltage";   // 전압을 고르지 않고 무입력 복귀 (랭킹 기록 없음)
    public const string EndAbortedBeforeRun = "aborted_before_run"; // 달리기 전에 빠짐
    public const string EndDisabled = "disabled";          // 설정창에서 쳇바퀴 화면을 사용 안 함으로 바꿈
    public const string EndAppQuit = "app_quit";           // 체험 중 앱 종료

    private class Session
    {
        public string id;
        public string roundId;
        public int wheelId;
        public DateTime start;
        public string mode = "";
        public WheelSession.State state;
        public float stateEnter;

        public bool ran;
        public float runSeconds, energyWh, scaledWh, distanceM, maxSpeedKmh, avgWatt;
        public int gripReleaseCount;
        public float gripReleaseSeconds, zeroSpeedSeconds;
        public bool gripReleased;

        public string voltageId = "";
        public float voltageChoiceSeconds = -1f;
        public float saleWon = -1f;
    }

    private readonly Dictionary<WheelSession, Session> open = new Dictionary<WheelSession, Session>();
    private readonly List<WheelSession> sessions = new List<WheelSession>();
    private string roundId = "";

    private static string F(float v, string format = "0.##") => v.ToString(format, CultureInfo.InvariantCulture);

    public string SessionsKind => SessionsFile;

    private void Start()
    {
        sessions.AddRange(FindObjectsOfType<WheelSession>());
        foreach (var s in sessions) s.OnStateChanged += OnStateChanged;
        if (GameRound.Instance != null) GameRound.Instance.OnPhaseChanged += OnPhaseChanged;
        else Debug.LogWarning("[Stats] GameRound 없음 - 회차 번호(round_id) 없이 기록");
        StatsRecorder.WriteText(ReadmeName, BuildReadme());
        Debug.Log($"[Stats] 관람 통계 기록 폴더: {StatsRecorder.Folder} (README.txt 갱신)");
    }

    private void OnDestroy()
    {
        foreach (var s in sessions)
            if (s != null) s.OnStateChanged -= OnStateChanged;
        if (GameRound.Instance != null) GameRound.Instance.OnPhaseChanged -= OnPhaseChanged;
    }

    private void OnApplicationQuit()
    {
        foreach (var pair in new List<KeyValuePair<WheelSession, Session>>(open))
            Close(pair.Key, pair.Value, EndAppQuit);
        open.Clear();
    }

    private void OnPhaseChanged(GameRound.Phase phase)
    {
        if (phase == GameRound.Phase.Open) roundId = DateTime.Now.ToString("yyyyMMdd-HHmmss");
    }

    // 달리기 중 손잡이·멈춘 시간은 매 프레임 세션 값을 보고 모은다
    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        foreach (var pair in open)
        {
            var ws = pair.Key;
            var s = pair.Value;
            if (ws == null || ws.Current != WheelSession.State.Run) continue;

            if (ws.SpeedKmh < StopSpeedKmh) s.zeroSpeedSeconds += dt;

            bool released = ws.HandsReleased;
            if (released) s.gripReleaseSeconds += dt;
            if (released != s.gripReleased)
            {
                s.gripReleased = released;
                if (released) s.gripReleaseCount++;
            }
        }
    }

    private void OnStateChanged(WheelSession ws, WheelSession.State next)
    {
        open.TryGetValue(ws, out Session s);

        switch (next)
        {
            case WheelSession.State.Join:
                if (s == null)
                {
                    var now = DateTime.Now;
                    s = new Session
                    {
                        id = $"{now:yyyyMMdd-HHmmss}-{ws.WheelId}",
                        roundId = roundId,
                        wheelId = ws.WheelId,
                        start = now,
                    };
                    open[ws] = s;
                }
                break;

            case WheelSession.State.Countdown:
                if (s != null && ws.Round != null) s.mode = ws.Round.IsSolo ? "solo" : "duo";
                break;

            case WheelSession.State.SelectVoltage:
                // 대기화면으로 돌아가면 값이 지워지므로 달리기가 끝난 지금 적어 둔다
                if (s != null)
                {
                    s.ran = true;
                    s.runSeconds = ws.RunElapsed;
                    s.energyWh = ws.EnergyWh;
                    s.scaledWh = ws.ScaledEnergyWh;
                    s.distanceM = ws.DistanceM;
                    s.maxSpeedKmh = ws.MaxSpeedKmh;
                    s.avgWatt = ws.AverageWatt;
                }
                break;

            case WheelSession.State.Sale:
                if (s != null)
                {
                    s.voltageId = ws.Sale.voltageId ?? "";
                    s.voltageChoiceSeconds = Time.unscaledTime - s.stateEnter;
                    s.saleWon = ws.Sale.saleWon;
                }
                break;

            case WheelSession.State.Idle:
                if (s != null)
                {
                    string reason = !ws.Enabled ? EndDisabled
                        : s.state == WheelSession.State.Ranking ? EndCompleted
                        : s.state == WheelSession.State.SelectVoltage ? EndIdleVoltage
                        : s.state == WheelSession.State.Sale ? EndCompleted
                        : EndAbortedBeforeRun;
                    Close(ws, s, reason);
                    open.Remove(ws);
                }
                return;
        }

        if (s != null)
        {
            s.state = next;
            s.stateEnter = Time.unscaledTime;
        }
    }

    private void Close(WheelSession ws, Session s, string reason)
    {
        var end = DateTime.Now;
        float avgSpeed = s.ran && s.runSeconds > 0f ? s.distanceM / s.runSeconds * 3.6f : 0f;
        var row = new[]
        {
            s.start.ToString("yyyy-MM-dd"), s.start.ToString("HH:mm:ss"), end.ToString("HH:mm:ss"),
            F((float)(end - s.start).TotalSeconds, "0.0"),
            s.id, s.roundId, s.wheelId.ToString(), s.mode, reason,
            s.ran ? F(s.runSeconds, "0.0") : "",
            s.ran ? F(s.energyWh, "0.###") : "",
            s.ran ? F(s.scaledWh, "0.#") : "",
            s.ran ? F(s.distanceM, "0.#") : "",
            s.ran ? F(avgSpeed, "0.0") : "",
            s.ran ? F(s.maxSpeedKmh, "0.0") : "",
            s.ran ? F(s.avgWatt, "0.#") : "",
            s.ran ? s.gripReleaseCount.ToString() : "",
            s.ran ? F(s.gripReleaseSeconds, "0.0") : "",
            s.ran ? F(s.zeroSpeedSeconds, "0.0") : "",
            s.voltageId,
            s.voltageChoiceSeconds >= 0f ? F(s.voltageChoiceSeconds, "0.0") : "",
            s.saleWon >= 0f ? F(s.saleWon, "0.#") : "",
        };

        StatsRecorder.Append(SessionsFile, Header(SessionColumns), row);
        Debug.Log($"[Stats] 쳇바퀴 {s.wheelId} 체험 기록: {reason}, {s.mode}, {row[3]}s, 평균 {row[13]}km/h, 손잡이 놓음 {row[16]}회");
    }

    // ── 통계 화면 (최근 7일) ────────────────────────────

    public void Build(StatsReport report, IReadOnlyList<Dictionary<string, string>> rows, IReadOnlyList<int> dayIndex, DateTime from, int days)
    {
        int total = rows.Count;
        int completed = 0, ran = 0, duo = 0, gripped = 0;
        float energySum = 0f, speedSum = 0f;
        var perDay = new int[days];
        var perDayCompleted = new int[days];
        var reasons = new Dictionary<string, int>();
        var voltages = new Dictionary<string, int>();
        int voltageTotal = 0;

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            string reason = StatsMath.Get(row, "end_reason");
            reasons[reason] = (reasons.TryGetValue(reason, out int n) ? n : 0) + 1;
            bool done = reason == EndCompleted;
            if (done) completed++;
            perDay[dayIndex[i]]++;
            if (done) perDayCompleted[dayIndex[i]]++;
            if (StatsMath.Get(row, "mode") == "duo") duo++;

            if (StatsMath.Get(row, "run_s") != "")
            {
                ran++;
                energySum += StatsMath.Float(row, "energy_wh");
                speedSum += StatsMath.Float(row, "avg_speed_kmh");
                if (StatsMath.Int(row, "grip_release_count") > 0) gripped++;
            }

            string v = StatsMath.Get(row, "voltage_id");
            if (v != "")
            {
                voltages[v] = (voltages.TryGetValue(v, out int m) ? m : 0) + 1;
                voltageTotal++;
            }
        }

        report.AddTile("체험 수", $"{total}회");
        report.AddTile("완료율", $"{StatsMath.Percent(completed, total)}%");
        report.AddTile("2인 경주", $"{StatsMath.Percent(duo, total)}%");
        report.AddTile("평균 발전량", ran > 0 ? $"{energySum / ran:0.00}Wh" : "-");
        report.AddTile("평균 속도", ran > 0 ? $"{speedSum / ran:0.0}km/h" : "-");
        report.AddTile("손잡이 놓음", $"{StatsMath.Percent(gripped, ran)}%");

        for (int d = 0; d < days; d++)
            if (perDay[d] > 0) report.SetDayValue(d, $"{perDay[d]}회 · 완료 {StatsMath.Percent(perDayCompleted[d], perDay[d])}%");

        report.categoryHeader = "끝난 방식 · 송전전압 선택";
        AddReason(report, reasons, total, EndCompleted, "완료 (랭킹까지)");
        AddReason(report, reasons, total, EndIdleVoltage, "전압 미선택 복귀");
        AddReason(report, reasons, total, EndAbortedBeforeRun, "달리기 전 중단");
        int other = Count(reasons, EndDisabled) + Count(reasons, EndAppQuit);
        report.AddCategory("화면 끔·앱 종료", total > 0 ? (float)other / total : 0f, $"{other}회 ({StatsMath.Percent(other, total)}%)");

        var cfg = JsonManager.instance != null ? JsonManager.instance.gameDynamicData : null;
        if (cfg != null && cfg.voltages != null)
        {
            foreach (var option in cfg.voltages)
            {
                if (report.categories.Count >= StatsReport.MaxCategories) break;
                int c = Count(voltages, option.id);
                report.AddCategory($"전압: {option.label}", voltageTotal > 0 ? (float)c / voltageTotal : 0f, $"{c}회 ({StatsMath.Percent(c, voltageTotal)}%)");
            }
        }
    }

    private static int Count(Dictionary<string, int> map, string key) => map.TryGetValue(key, out int n) ? n : 0;

    private static void AddReason(StatsReport report, Dictionary<string, int> reasons, int total, string key, string label)
    {
        int n = Count(reasons, key);
        report.AddCategory(label, total > 0 ? (float)n / total : 0f, $"{n}회 ({StatsMath.Percent(n, total)}%)");
    }
}
