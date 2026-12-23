namespace HaoNav;

/// <summary>农历换算（干支年/传统月名/日名），按公历日期缓存，零重复计算</summary>
public static class Lunar
{
    private static readonly string[] Stems = { "甲", "乙", "丙", "丁", "戊", "己", "庚", "辛", "壬", "癸" };
    private static readonly string[] Branches = { "子", "丑", "寅", "卯", "辰", "巳", "午", "未", "申", "酉", "戌", "亥" };
    private static readonly string[] MonthNames = { "正", "二", "三", "四", "五", "六", "七", "八", "九", "十", "冬", "腊" };
    private static readonly string[] DayTens = { "初", "十", "廿", "三" };
    private static readonly string[] DayOnes = { "一", "二", "三", "四", "五", "六", "七", "八", "九", "十" };

    private static DateOnly _cachedDay;
    private static LunarInfo? _cachedInfo;

    public static LunarInfo? Now()
    {
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        if (_cachedDay == today && _cachedInfo != null) return _cachedInfo;

        try
        {
            var cal = new System.Globalization.ChineseLunisolarCalendar();
            int y = cal.GetYear(now);
            int leap = cal.GetLeapMonth(y);          // >0 表示第 leap 个月是闰月
            int m = cal.GetMonth(now), d = cal.GetDayOfMonth(now);
            bool isLeap = leap != 0 && m == leap;
            int realMonth = leap != 0 && m > leap ? m - 1 : m; // 跳过闰月位

            var cycle = (y - 4) % 60;
            var gz = Stems[cycle % 10] + Branches[cycle % 12] + "年";
            var month = (isLeap ? "闰" : "") + MonthNames[realMonth - 1] + "月";
            var day = DayName(d);
            var info = new LunarInfo { Ganzhi = gz, Month = month, Day = day, Text = $"{gz}{month}{day}" };
            _cachedInfo = info;
            _cachedDay = today;
            return info;
        }
        catch
        {
            return null;
        }
    }

    private static string DayName(int d)
    {
        if (d == 10) return "初十";
        if (d == 20) return "二十";
        if (d == 30) return "三十";
        return DayTens[d / 10] + DayOnes[d % 10 - 1];
    }
}
