using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 운영자용 관람 통계 화면 (최근 days일). 프리팹: Assets/2.Model/Prefabs/Common/Canvas_Stats.prefab
// (Exhibit Kit v1.0.3 통계 모듈을 옮겨 온 것. 이 프로젝트는 Kit 과 클래스 이름이 겹쳐 Kit 을 설치하지 못해
//  HotkeyHelp → ShortcutHelp, ExhibitConfigBase → JsonManager 로만 바꿨다. 화면 구성·디자인은 Kit 과 같다)
//  - 화면 좌측 상단 숨은 구역(SecretTapZone)을 2초 안에 5번 누르면 연다.
//  - 닫기 버튼, ESC, 무입력 idleTimeoutSeconds(공통 설정)가 지나면 닫힌다.
//  - 이 화면에서 한 조작은 관람 통계에 넣지 않는다 (배경이 아래 체험 화면 입력을 막는다).
//  - 화면 구성은 고정. 숫자는 씬의 IStatsReportBuilder(프로젝트)가 채운다. 없으면 체험 수만 보여 준다.
// 이 스크립트는 항상 켜져 있는 캔버스 루트에 두고 panelRoot를 켜고 끈다.
public class StatsPanel : MonoBehaviour
{
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private SecretTapZone tapZone;
    [SerializeField] private Button closeButton;
    [SerializeField] private KeyCode closeKey = KeyCode.Escape;
    [SerializeField] private int days = 7;
    [Tooltip("IStatsReportBuilder 를 구현한 컴포넌트. 비워두면 씬에서 찾는다")]
    [SerializeField] private MonoBehaviour reportBuilder;

    [Header("화면 (프리팹 생성 도구가 연결)")]
    [SerializeField] private TMP_Text periodText;
    [SerializeField] private GameObject[] tileRoots;
    [SerializeField] private TMP_Text[] tileLabels;
    [SerializeField] private TMP_Text[] tileValues;
    [SerializeField] private TMP_Text dayHeaderText;
    [SerializeField] private StatsBarRow[] dayRows;
    [SerializeField] private TMP_Text categoryHeaderText;
    [SerializeField] private StatsBarRow[] categoryRows;
    [SerializeField] private TMP_Text folderText;

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

    private float lastInputTime;
    private static readonly string[] Week = { "일", "월", "화", "수", "목", "금", "토" };

    private void Awake()
    {
        if (tapZone != null) tapZone.OnTriggered += () => SetVisible(true);
        if (closeButton != null) closeButton.onClick.AddListener(() => SetVisible(false));
    }

    private void Start()
    {
        int taps = tapZone != null ? tapZone.TapCount : 5;
        ShortcutHelp.Register(this, $"좌상단 {taps}회", $"관람 통계 화면 (최근 {days}일) 열기 - 화면 좌측 상단을 2초 안에 {taps}번 터치·클릭", $"{OperatorDisplay.DisplayName} (운영자 화면)");
        ShortcutHelp.Register(this, closeKey, "관람 통계 화면이 열려 있으면 닫기 (설정창보다 먼저)", "관람 통계 화면");
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    private void OnDestroy() => ShortcutHelp.Unregister(this);

    private void OnDisable()
    {
        if (IsOpen) EscapeGuard.SetOpen(false);
    }

    private void Update()
    {
        if (!IsOpen) return;

        if (Input.anyKeyDown || Input.touchCount > 0 || Input.GetMouseButton(0))
            lastInputTime = Time.unscaledTime;

        if (Input.GetKeyDown(closeKey))
        {
            EscapeGuard.Consume();
            SetVisible(false);
            return;
        }

        var config = JsonManager.instance != null ? JsonManager.instance.gameDynamicData : null;
        float idle = config != null ? config.idleTimeoutSeconds : 0f;
        if (idle > 0f && Time.unscaledTime - lastInputTime >= idle)
        {
            Debug.Log("[Stats] 무입력 - 통계 화면 닫기");
            SetVisible(false);
        }
    }

    public void SetVisible(bool show)
    {
        if (panelRoot == null || show == IsOpen) return;
        if (show) Refresh();
        panelRoot.SetActive(show);
        EscapeGuard.SetOpen(show);
        lastInputTime = Time.unscaledTime;
        Debug.Log($"[Stats] 통계 화면 {(show ? "열기" : "닫기")}");
    }

    private IStatsReportBuilder FindBuilder()
    {
        if (reportBuilder is IStatsReportBuilder assigned) return assigned;
        foreach (var behaviour in FindObjectsOfType<MonoBehaviour>(true))
            if (behaviour is IStatsReportBuilder found) return found;
        return null;
    }

    public void Refresh()
    {
        DateTime today = DateTime.Today;
        DateTime from = today.AddDays(-(days - 1));
        IStatsReportBuilder builder = FindBuilder();
        string kind = builder != null ? builder.SessionsKind : "sessions";

        var rows = new List<Dictionary<string, string>>();
        var dayIndex = new List<int>();
        var perDay = new int[days];
        foreach (var row in StatsRecorder.Read(kind, from, today))
        {
            if (!StatsMath.TryDate(row, out DateTime date)) continue;
            int day = (date - from).Days;
            if (day < 0 || day >= days) continue;
            rows.Add(row);
            dayIndex.Add(day);
            perDay[day]++;
        }

        var report = new StatsReport();
        int maxDay = 1;
        foreach (int n in perDay) maxDay = Mathf.Max(maxDay, n);
        for (int i = 0; i < days; i++)
        {
            DateTime d = from.AddDays(i);
            report.days.Add(new StatsReport.Bar
            {
                label = $"{d:MM.dd} ({Week[(int)d.DayOfWeek]})",
                ratio = (float)perDay[i] / maxDay,
                value = $"{perDay[i]}회",
            });
        }

        if (builder != null)
        {
            try { builder.Build(report, rows, dayIndex, from, days); }
            catch (Exception ex) { Debug.LogError($"[Stats] 통계 계산 실패: {ex}"); }
        }
        else report.AddTile("체험 수", $"{rows.Count}회");

        Show(report, from, today);
    }

    private void Show(StatsReport report, DateTime from, DateTime today)
    {
        if (periodText != null) periodText.text = $"{from:yyyy.MM.dd} ~ {today:yyyy.MM.dd} (최근 {days}일)";

        for (int i = 0; tileRoots != null && i < tileRoots.Length; i++)
        {
            bool on = i < report.tiles.Count;
            if (tileRoots[i] != null) tileRoots[i].SetActive(on);
            if (!on) continue;
            if (tileLabels != null && i < tileLabels.Length && tileLabels[i] != null) tileLabels[i].text = report.tiles[i].label;
            if (tileValues != null && i < tileValues.Length && tileValues[i] != null) tileValues[i].text = report.tiles[i].value;
        }

        if (dayHeaderText != null) dayHeaderText.text = report.dayHeader;
        ShowBars(dayRows, report.days);

        bool hasCategories = report.categories.Count > 0;
        if (categoryHeaderText != null)
        {
            categoryHeaderText.gameObject.SetActive(hasCategories);
            categoryHeaderText.text = report.categoryHeader;
        }
        ShowBars(categoryRows, report.categories);

        if (folderText != null) folderText.text = $"기록 폴더: {StatsRecorder.Folder}";
    }

    private static void ShowBars(StatsBarRow[] rows, List<StatsReport.Bar> bars)
    {
        for (int i = 0; rows != null && i < rows.Length; i++)
        {
            if (rows[i] == null) continue;
            bool on = i < bars.Count;
            rows[i].gameObject.SetActive(on);
            if (on) rows[i].Set(bars[i].label, bars[i].ratio, bars[i].value);
        }
    }
}
