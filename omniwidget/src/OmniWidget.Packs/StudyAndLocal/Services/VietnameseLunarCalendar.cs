using System;
using System.Collections.Generic;

namespace OmniWidget.Packs.StudyAndLocal.Services;

public record LunarDateInfo(
    int Day,
    int Month,
    int Year,
    bool IsLeapMonth,
    string CanChiYear,
    string CanChiMonth,
    string CanChiDay,
    string SolarTerm,
    string? SpecialDayName,
    string? HolidayReminder);

/// <summary>
/// Thuật toán tính Âm lịch Việt Nam (múi giờ UTC+7) chính xác, chạy hoàn toàn Offline
/// dựa trên các công thức thiên văn của Hồ Ngọc Đức.
/// </summary>
public static class VietnameseLunarCalendar
{
    private static readonly string[] CanList = { "Giáp", "Ất", "Bính", "Đinh", "Mậu", "Kỷ", "Canh", "Tân", "Nhâm", "Quý" };
    private static readonly string[] ChiList = { "Tý", "Sửu", "Dần", "Mão", "Thìn", "Tỵ", "Ngọ", "Mùi", "Thân", "Dậu", "Tuất", "Hợi" };

    private static readonly string[] SolarTerms =
    {
        "Xuân phân", "Thanh minh", "Cốc vũ", "Lập hạ", "Tiểu mãn", "Mang chủng",
        "Hạ chí", "Tiểu thử", "Đại thử", "Lập thu", "Xử thử", "Bạch lộ",
        "Thu phân", "Hàn lộ", "Sương giáng", "Lập đông", "Tiểu tuyết", "Đại tuyết",
        "Đông chí", "Tiểu hàn", "Đại hàn", "Lập xuân", "Vũ thủy", "Kinh trập"
    };

    public static int SolarToJulian(int day, int month, int year)
    {
        int a = (14 - month) / 12;
        int y = year + 4800 - a;
        int m = month + 12 * a - 3;
        return day + (153 * m + 2) / 5 + 365 * y + y / 4 - y / 100 + y / 400 - 32045;
    }

    public static (int Day, int Month, int Year) JulianToSolar(int jd)
    {
        int a = jd + 32044;
        int b = (4 * a + 3) / 146097;
        int c = a - (146097 * b) / 4;
        int d = (4 * c + 3) / 1461;
        int e = c - (1461 * d) / 4;
        int m = (5 * e + 2) / 153;
        int day = e - (153 * m + 2) / 5 + 1;
        int month = m + 3 - 12 * (m / 10);
        int year = 100 * b + d - 4800 + m / 10;
        return (day, month, year);
    }

    public static int GetNewMoonDay(int k, double timeZone = 7.0)
    {
        double t = k / 1236.85;
        double t2 = t * t;
        double t3 = t2 * t;
        double t4 = t3 * t;
        double dr = Math.PI / 180.0;

        double jd1 = 2415020.75933 + 29.53058868 * k + 0.0001178 * t2 - 0.000000155 * t4
                     + 0.00033 * Math.Sin((166.56 + 132.87 * t - 0.009173 * t2) * dr);
        double m = 359.2242 + 29.10535608 * k - 0.0000333 * t2 - 0.00000347 * t3;
        double mpr = 306.0253 + 385.81691806 * k + 0.0107306 * t2 + 0.00001236 * t3;
        double f = 21.2964 + 390.67050646 * k - 0.0016528 * t2 - 0.00000239 * t3;

        double c = (0.1734 - 0.000393 * t) * Math.Sin(m * dr)
                   + 0.0021 * Math.Sin(2 * m * dr)
                   - 0.4068 * Math.Sin(mpr * dr)
                   + 0.0161 * Math.Sin(2 * mpr * dr)
                   - 0.0004 * Math.Sin(3 * mpr * dr)
                   + 0.0104 * Math.Sin(2 * f * dr)
                   - 0.0051 * Math.Sin((m + mpr) * dr)
                   - 0.0074 * Math.Sin((m - mpr) * dr)
                   + 0.0004 * Math.Sin((2 * f + m) * dr)
                   - 0.0004 * Math.Sin((2 * f - m) * dr)
                   - 0.0006 * Math.Sin((2 * f + mpr) * dr)
                   + 0.0010 * Math.Sin((2 * f - mpr) * dr)
                   + 0.0005 * Math.Sin((m + 2 * mpr) * dr);

        double jdNew = jd1 + c;
        return (int)Math.Floor(jdNew + 0.5 + timeZone / 24.0);
    }

    public static double GetSunLongitude(int dayNumber, double timeZone = 7.0)
    {
        double t = (dayNumber - 2451545.5 - timeZone / 24.0) / 36525.0;
        double t2 = t * t;
        double dr = Math.PI / 180.0;

        double l0 = 280.46645 + 36000.76983 * t + 0.0003032 * t2;
        double l1 = 357.52910 + 35999.05030 * t - 0.0001559 * t2 - 0.00000048 * t * t2;
        double c = (1.914600 - 0.004817 * t - 0.000014 * t2) * Math.Sin(l1 * dr)
                   + (0.019993 - 0.000101 * t) * Math.Sin(2 * l1 * dr)
                   + 0.000290 * Math.Sin(3 * l1 * dr);

        double theta = l0 + c;
        theta = theta * dr;
        theta = theta - Math.PI * 2 * Math.Floor(theta / (Math.PI * 2));
        return theta;
    }

    public static int GetLunarMonth11(int yy, double timeZone = 7.0)
    {
        double off = SolarToJulian(31, 12, yy) - 2415021.0769986;
        int k = (int)Math.Floor(off / 29.530588853);
        int nm = GetNewMoonDay(k, timeZone);
        int sunLong = (int)Math.Floor(GetSunLongitude(nm, timeZone) / (Math.PI / 6.0));
        if (sunLong >= 9)
        {
            nm = GetNewMoonDay(k - 1, timeZone);
        }
        return nm;
    }

    public static int GetLeapMonthOffset(int a11, double timeZone = 7.0)
    {
        int k0 = (int)Math.Floor((a11 - 2415021.0769986) / 29.530588853 + 0.5);
        int k = k0;
        int arc = (int)Math.Floor(GetSunLongitude(GetNewMoonDay(k, timeZone), timeZone) / (Math.PI / 6.0));
        int last;
        do
        {
            last = arc;
            k++;
            arc = (int)Math.Floor(GetSunLongitude(GetNewMoonDay(k, timeZone), timeZone) / (Math.PI / 6.0));
        } while (arc != last && (k - k0) < 14);

        return k - k0 - 1;
    }

    public static (int Day, int Month, int Year, bool IsLeap) ConvertSolarToLunar(int dd, int mm, int yy, double timeZone = 7.0)
    {
        int dayNumber = SolarToJulian(dd, mm, yy);
        int k = (int)Math.Floor((dayNumber - 2415021.0769986) / 29.530588853);
        int monthStart = GetNewMoonDay(k + 1, timeZone);
        if (monthStart > dayNumber)
        {
            monthStart = GetNewMoonDay(k, timeZone);
        }

        int a11 = GetLunarMonth11(yy, timeZone);
        int b11 = a11;
        int lunarYear;

        if (a11 >= monthStart)
        {
            lunarYear = yy;
            a11 = GetLunarMonth11(yy - 1, timeZone);
        }
        else
        {
            lunarYear = yy + 1;
            b11 = GetLunarMonth11(yy + 1, timeZone);
        }

        int lunarDay = dayNumber - monthStart + 1;
        int diff = (int)Math.Floor((monthStart - a11) / 29.0);
        int lunarMonth = diff + 11;
        bool isLeap = false;

        if (b11 - a11 > 365)
        {
            int leapMonthDiff = GetLeapMonthOffset(a11, timeZone);
            if (diff >= leapMonthDiff)
            {
                lunarMonth = diff + 10;
                if (diff == leapMonthDiff)
                {
                    isLeap = true;
                }
            }
        }

        if (lunarMonth > 12)
        {
            lunarMonth -= 12;
        }

        if (lunarMonth >= 11 && diff < 4)
        {
            lunarYear--;
        }

        return (lunarDay, lunarMonth, lunarYear, isLeap);
    }

    public static string GetCanChiYear(int lunarYear)
    {
        int can = (lunarYear + 6) % 10;
        int chi = (lunarYear + 8) % 12;
        return $"{CanList[can]} {ChiList[chi]}";
    }

    public static string GetCanChiMonth(int lunarYear, int lunarMonth)
    {
        int can = (lunarYear * 12 + lunarMonth + 3) % 10;
        int chi = (lunarMonth + 1) % 12;
        return $"{CanList[can]} {ChiList[chi]}";
    }

    public static string GetCanChiDay(int solarDay, int solarMonth, int solarYear)
    {
        int jd = SolarToJulian(solarDay, solarMonth, solarYear);
        int can = (jd + 9) % 10;
        int chi = (jd + 1) % 12;
        return $"{CanList[can]} {ChiList[chi]}";
    }

    public static string GetSolarTerm(int solarDay, int solarMonth, int solarYear, double timeZone = 7.0)
    {
        int jd = SolarToJulian(solarDay, solarMonth, solarYear);
        double theta = GetSunLongitude(jd, timeZone);
        int index = (int)Math.Floor(theta / (Math.PI / 12.0)) % 24;
        if (index < 0) index += 24;
        return SolarTerms[index];
    }

    public static LunarDateInfo GetLunarDate(DateTime solarDate)
    {
        int dd = solarDate.Day;
        int mm = solarDate.Month;
        int yy = solarDate.Year;

        var (lunarDay, lunarMonth, lunarYear, isLeap) = ConvertSolarToLunar(dd, mm, yy);
        string canChiYear = GetCanChiYear(lunarYear);
        string canChiMonth = GetCanChiMonth(lunarYear, lunarMonth);
        string canChiDay = GetCanChiDay(dd, mm, yy);
        string solarTerm = GetSolarTerm(dd, mm, yy);

        string? specialName = GetSpecialDayName(solarDate, lunarDay, lunarMonth, isLeap);
        string? holidayReminder = GetHolidayReminder(solarDate, lunarDay, lunarMonth);

        return new LunarDateInfo(
            lunarDay,
            lunarMonth,
            lunarYear,
            isLeap,
            canChiYear,
            canChiMonth,
            canChiDay,
            solarTerm,
            specialName,
            holidayReminder
        );
    }

    public static string? GetSpecialDayName(DateTime solarDate, int lunarDay, int lunarMonth, bool isLeap)
    {
        // 1. Lễ Âm Lịch
        if (!isLeap)
        {
            if (lunarMonth == 1 && lunarDay == 1) return "Tết Nguyên Đán (Mùng 1)";
            if (lunarMonth == 1 && lunarDay == 2) return "Tết Nguyên Đán (Mùng 2)";
            if (lunarMonth == 1 && lunarDay == 3) return "Tết Nguyên Đán (Mùng 3)";
            if (lunarMonth == 1 && lunarDay == 15) return "Tết Nguyên Tiêu (Rằm tháng Giêng)";
            if (lunarMonth == 3 && lunarDay == 10) return "Giỗ Tổ Hùng Vương (10/3 ÂL)";
            if (lunarMonth == 4 && lunarDay == 15) return "Lễ Phật Đản (15/4 ÂL)";
            if (lunarMonth == 5 && lunarDay == 5) return "Tết Đoan Ngọ (5/5 ÂL)";
            if (lunarMonth == 7 && lunarDay == 15) return "Lễ Vu Lan & Báo Hiếu (15/7 ÂL)";
            if (lunarMonth == 8 && lunarDay == 15) return "Tết Trung Thu (15/8 ÂL)";
            if (lunarMonth == 12 && lunarDay == 23) return "Tết Táo Quân (23 tháng Chạp)";
            if (lunarMonth == 12)
            {
                var tomorrow = solarDate.AddDays(1);
                var (tomLDay, tomLMonth, _, _) = ConvertSolarToLunar(tomorrow.Day, tomorrow.Month, tomorrow.Year);
                if (tomLMonth == 1 && tomLDay == 1) return "Đêm Giao Thừa";
            }
        }

        // 2. Lễ Dương Lịch tại Việt Nam
        if (solarDate.Month == 1 && solarDate.Day == 1) return "Tết Dương Lịch";
        if (solarDate.Month == 2 && solarDate.Day == 14) return "Lễ Tình Nhân (Valentine)";
        if (solarDate.Month == 3 && solarDate.Day == 8) return "Quốc tế Phụ nữ";
        if (solarDate.Month == 4 && solarDate.Day == 30) return "Giải phóng miền Nam (30/4)";
        if (solarDate.Month == 5 && solarDate.Day == 1) return "Quốc tế Lao động (1/5)";
        if (solarDate.Month == 9 && solarDate.Day == 2) return "Quốc khánh Việt Nam (2/9)";
        if (solarDate.Month == 10 && solarDate.Day == 20) return "Phụ nữ Việt Nam (20/10)";
        if (solarDate.Month == 11 && solarDate.Day == 20) return "Nhà giáo Việt Nam (20/11)";
        if (solarDate.Month == 12 && solarDate.Day == 24) return "Lễ Giáng Sinh (Noel)";

        // 3. Mùng 1 & Rằm hàng tháng
        if (lunarDay == 1) return "Mùng 1 (Đầu tháng Âm)";
        if (lunarDay == 15) return "Ngày Rằm (15 Âm Lịch)";

        return null;
    }

    public static string? GetHolidayReminder(DateTime solarDate, int lunarDay, int lunarMonth)
    {
        // 1. Nhắc nhở Mùng 1 và Rằm
        if (lunarDay == 1) return "Hôm nay là Mùng 1!";
        if (lunarDay == 15) return "Hôm nay là ngày Rằm!";
        if (lunarDay == 14) return "Ngày mai là ngày Rằm (15 ÂL)";

        // 2. Đếm ngược tới Mùng 1 hoặc Rằm sắp tới gần
        if (lunarDay >= 26)
        {
            for (int i = 1; i <= 6; i++)
            {
                var next = solarDate.AddDays(i);
                var (lDay, _, _, _) = ConvertSolarToLunar(next.Day, next.Month, next.Year);
                if (lDay == 1)
                {
                    return i == 1 ? "Ngày mai là Mùng 1!" : $"Còn {i} ngày đến Mùng 1";
                }
            }
        }
        if (lunarDay >= 11 && lunarDay < 14)
        {
            int daysUntilRam = 15 - lunarDay;
            return $"Còn {daysUntilRam} ngày đến ngày Rằm";
        }

        // 3. Kiểm tra các ngày lễ lớn trong vòng 30 ngày tới
        for (int i = 1; i <= 30; i++)
        {
            var nextDate = solarDate.AddDays(i);
            var (lDay, lMonth, _, isLeap) = ConvertSolarToLunar(nextDate.Day, nextDate.Month, nextDate.Year);

            if (!isLeap && lMonth == 1 && lDay == 1)
            {
                return $"Còn {i} ngày đến Tết Nguyên Đán";
            }
            if (!isLeap && lMonth == 3 && lDay == 10)
            {
                return $"Còn {i} ngày đến Giỗ Tổ Hùng Vương";
            }
            if (nextDate.Month == 4 && nextDate.Day == 30)
            {
                return $"Còn {i} ngày đến 30/4";
            }
            if (nextDate.Month == 9 && nextDate.Day == 2)
            {
                return $"Còn {i} ngày đến Quốc Khánh 2/9";
            }
        }

        return null;
    }
}
