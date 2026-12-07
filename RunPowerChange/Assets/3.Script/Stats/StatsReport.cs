using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// 통계 화면(StatsPanel)에 보여 줄 내용. 화면 구성은 패키지에 고정이고, 프로젝트는 IStatsReportBuilder 로 숫자만 채운다.
//  - 요약 칸(tiles)     : 최대 6칸 (3 x 2)
//  - 날짜별 막대(days)  : 패키지가 날짜별 체험 수로 미리 채움. 값 글자만 바꿔도 된다 (예: "12회 · 성공 25%")
//  - 항목별 막대(categories) : 최대 8줄 (끝난 방식, 많이 쓴 기능 등). 비워 두면 숨김
public class StatsReport
{
    public const int MaxTiles = 6;
    public const int MaxCategories = 8;

    public struct Tile
    {
        public string label;
        public string value;
    }

    public struct Bar
    {
        public string label;
        public float ratio; // 0~1
        public string value;
    }

    public readonly List<Tile> tiles = new List<Tile>();
    public string dayHeader = "날짜별 체험 수";
    public readonly List<Bar> days = new List<Bar>();
    public string categoryHeader = "";
    public readonly List<Bar> categories = new List<Bar>();

    public void AddTile(string label, string value) => tiles.Add(new Tile { label = label, value = value });
    public void AddCategory(string label, float ratio, string value) => categories.Add(new Bar { label = label, ratio = ratio, value = value });

    public void SetDayValue(int index, string value)
    {
        if (index < 0 || index >= days.Count) return;
        var bar = days[index];
        bar.value = value;
        days[index] = bar;
    }
}

// 프로젝트가 구현한다 (씬의 아무 컴포넌트, StatsPanel 이 찾는다).
public interface IStatsReportBuilder
{
    // 읽을 CSV 종류 (보통 "sessions")
    string SessionsKind { get; }

    // rows: from 부터 days 일 동안의 줄 (date 열 기준으로 이미 걸러짐). dayIndex[i] = rows[i] 의 날짜 칸 번호(0 = from).
    void Build(StatsReport report, IReadOnlyList<Dictionary<string, string>> rows, IReadOnlyList<int> dayIndex, DateTime from, int days);
}

// 통계 계산 도우미
public static class StatsMath
{
    public static string Get(Dictionary<string, string> row, string key) => row != null && row.TryGetValue(key, out string v) ? v : "";

    public static int Int(Dictionary<string, string> row, string key) =>
        int.TryParse(Get(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;

    public static float Float(Dictionary<string, string> row, string key) =>
        float.TryParse(Get(row, key), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;

    public static int Percent(int part, int whole) => whole > 0 ? Mathf.RoundToInt(part * 100f / whole) : 0;

    public static bool TryDate(Dictionary<string, string> row, out DateTime date) =>
        DateTime.TryParseExact(Get(row, "date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
}
