using System;
using OmniWidget.Packs.StudyAndLocal.Services;
using Xunit;

namespace OmniWidget.Tests;

public class VietnameseLunarCalendarTests
{
    [Theory]
    [InlineData(10, 2, 2024, 1, 1, 2024, false, "Giáp Thìn")] // Tết Giáp Thìn 2024
    [InlineData(29, 1, 2025, 1, 1, 2025, false, "Ất Tỵ")]   // Tết Ất Tỵ 2025
    [InlineData(17, 2, 2026, 1, 1, 2026, false, "Bính Ngọ")] // Tết Bính Ngọ 2026
    [InlineData(22, 1, 2023, 1, 1, 2023, false, "Quý Mão")]  // Tết Quý Mão 2023
    [InlineData(1, 2, 2022, 1, 1, 2022, false, "Nhâm Dần")]  // Tết Nhâm Dần 2022
    [InlineData(12, 2, 2021, 1, 1, 2021, false, "Tân Sửu")]  // Tết Tân Sửu 2021
    [InlineData(25, 1, 2020, 1, 1, 2020, false, "Canh Tý")]  // Tết Canh Tý 2020
    public void ConvertSolarToLunar_TetHolidays_ReturnsCorrectDateAndCanChi(
        int sDay, int sMonth, int sYear,
        int expectedLDay, int expectedLMonth, int expectedLYear,
        bool expectedIsLeap, string expectedCanChiYear)
    {
        var (lDay, lMonth, lYear, isLeap) = VietnameseLunarCalendar.ConvertSolarToLunar(sDay, sMonth, sYear);
        string canChiYear = VietnameseLunarCalendar.GetCanChiYear(lYear);

        Assert.Equal(expectedLDay, lDay);
        Assert.Equal(expectedLMonth, lMonth);
        Assert.Equal(expectedLYear, lYear);
        Assert.Equal(expectedIsLeap, isLeap);
        Assert.Equal(expectedCanChiYear, canChiYear);
    }

    [Fact]
    public void ConvertSolarToLunar_LeapMonth2023_IdentifiesLeapMonthCorrectly()
    {
        // Năm 2023 nhuận tháng 2 Âm lịch: ngày 22/03/2023 là ngày 1 tháng 2 nhuận năm Quý Mão
        var (lDay, lMonth, lYear, isLeap) = VietnameseLunarCalendar.ConvertSolarToLunar(22, 3, 2023);

        Assert.Equal(1, lDay);
        Assert.Equal(2, lMonth);
        Assert.Equal(2023, lYear);
        Assert.True(isLeap, "Ngày 22/03/2023 phải là tháng 2 nhuận năm 2023");
    }

    [Fact]
    public void ConvertSolarToLunar_LeapMonth2025_IdentifiesLeapMonthCorrectly()
    {
        // Năm 2025 nhuận tháng 6 Âm lịch: ngày 25/07/2025 là ngày 1 tháng 6 nhuận năm Ất Tỵ
        var (lDay, lMonth, lYear, isLeap) = VietnameseLunarCalendar.ConvertSolarToLunar(25, 7, 2025);

        Assert.Equal(1, lDay);
        Assert.Equal(6, lMonth);
        Assert.Equal(2025, lYear);
        Assert.True(isLeap, "Ngày 25/07/2025 phải là tháng 6 nhuận năm 2025");
    }

    [Fact]
    public void CanChi_CalculatesCorrectNames()
    {
        // 2024 = Giáp Thìn
        Assert.Equal("Giáp Thìn", VietnameseLunarCalendar.GetCanChiYear(2024));
        // 2025 = Ất Tỵ
        Assert.Equal("Ất Tỵ", VietnameseLunarCalendar.GetCanChiYear(2025));
        // 2026 = Bính Ngọ
        Assert.Equal("Bính Ngọ", VietnameseLunarCalendar.GetCanChiYear(2026));
        // 2027 = Đinh Mùi
        Assert.Equal("Đinh Mùi", VietnameseLunarCalendar.GetCanChiYear(2027));

        // Ngày 10/02/2024 (Mùng 1 Tết Giáp Thìn) là ngày Giáp Thìn
        string canChiDay = VietnameseLunarCalendar.GetCanChiDay(10, 2, 2024);
        Assert.Equal("Giáp Thìn", canChiDay);
    }

    [Fact]
    public void SolarTerm_ReturnsValidTerms()
    {
        // Ngày 21/03/2024 thường là Tiết Xuân phân
        string termSpring = VietnameseLunarCalendar.GetSolarTerm(21, 3, 2024);
        Assert.False(string.IsNullOrWhiteSpace(termSpring));

        // Ngày 22/12/2024 thường là Tiết Đông chí
        string termWinter = VietnameseLunarCalendar.GetSolarTerm(22, 12, 2024);
        Assert.False(string.IsNullOrWhiteSpace(termWinter));
    }

    [Fact]
    public void GetSpecialDayName_IdentifiesVietnameseHolidays()
    {
        // 10/02/2024 là Mùng 1 Tết Nguyên Đán
        var infoTet = VietnameseLunarCalendar.GetLunarDate(new DateTime(2024, 2, 10));
        Assert.Contains("Tết Nguyên Đán", infoTet.SpecialDayName);

        // 18/04/2024 là ngày 10/3 Âm Lịch (Giỗ Tổ Hùng Vương)
        var infoGioTo = VietnameseLunarCalendar.GetLunarDate(new DateTime(2024, 4, 18));
        Assert.Equal(10, infoGioTo.Day);
        Assert.Equal(3, infoGioTo.Month);
        Assert.Contains("Giỗ Tổ Hùng Vương", infoGioTo.SpecialDayName);

        // 30/04/2024 là Giải phóng miền Nam
        var info304 = VietnameseLunarCalendar.GetLunarDate(new DateTime(2024, 4, 30));
        Assert.Contains("Giải phóng miền Nam", info304.SpecialDayName);

        // 02/09/2024 là Quốc khánh
        var info29 = VietnameseLunarCalendar.GetLunarDate(new DateTime(2024, 9, 2));
        Assert.Contains("Quốc khánh", info29.SpecialDayName);
    }

    [Fact]
    public void GetHolidayReminder_Mung1AndRam_ReturnsReminder()
    {
        // Mùng 1
        var infoMung1 = VietnameseLunarCalendar.GetLunarDate(new DateTime(2024, 2, 10));
        Assert.Equal("Hôm nay là Mùng 1!", infoMung1.HolidayReminder);

        // Ngày 15 Âm (Rằm)
        var infoRam = VietnameseLunarCalendar.GetLunarDate(new DateTime(2024, 2, 24)); // 15 tháng Giêng
        Assert.Equal(15, infoRam.Day);
        Assert.Equal("Hôm nay là ngày Rằm!", infoRam.HolidayReminder);
    }

    private class FakeGamingModeService : OmniWidget.Core.PowerAndPerformance.IGamingModeService
    {
        public bool IsFullscreenAppActive { get; set; }
        public event EventHandler<OmniWidget.Core.PowerAndPerformance.GamingModeEventArgs>? StateChanged;

        public void StartMonitoring() { }
        public void StopMonitoring() { }
        public void Dispose() { }

        public void TriggerStateChange(bool active)
        {
            IsFullscreenAppActive = active;
            StateChanged?.Invoke(this, new OmniWidget.Core.PowerAndPerformance.GamingModeEventArgs(active, "game.exe"));
        }
    }

    [Fact]
    public void LunarCalendarWidgetViewModel_InitializesAndFreezesOnGamingMode()
    {
        var gaming = new FakeGamingModeService();
        var vm = new OmniWidget.Packs.StudyAndLocal.ViewModels.LunarCalendarWidgetViewModel(gaming);

        Assert.False(string.IsNullOrWhiteSpace(vm.SolarDay));
        Assert.False(string.IsNullOrWhiteSpace(vm.LunarDateFormatted));
        Assert.False(string.IsNullOrWhiteSpace(vm.CanChiYearFormatted));

        gaming.TriggerStateChange(true);
        Assert.True(vm.IsFrozen);

        gaming.TriggerStateChange(false);
        Assert.False(vm.IsFrozen);

        vm.Dispose();
    }

    [Fact]
    public void ConvertSolarToLunar_LeapMonth2020_IdentifiesLeapMonthCorrectly()
    {
        // Năm 2020 nhuận tháng 4 Âm lịch: ngày 23/05/2020 là mùng 1 tháng 4 nhuận năm Canh Tý
        var (lDay, lMonth, lYear, isLeap) = VietnameseLunarCalendar.ConvertSolarToLunar(23, 5, 2020);

        Assert.Equal(1, lDay);
        Assert.Equal(4, lMonth);
        Assert.Equal(2020, lYear);
        Assert.True(isLeap);
    }

    [Fact]
    public void GetSpecialDayName_GiaoThuaAndMajorHolidays_IdentifiedAccurately()
    {
        // 09/02/2024 là 30 tháng Chạp năm Quý Mão -> Đêm Giao Thừa (ngày mai là 1/1 Tết Giáp Thìn)
        var infoGiaoThua = VietnameseLunarCalendar.GetLunarDate(new DateTime(2024, 2, 9));
        Assert.Equal("Đêm Giao Thừa", infoGiaoThua.SpecialDayName);

        // 02/02/2024 là 23 tháng Chạp -> Tết Táo Quân
        var infoTaoQuan = VietnameseLunarCalendar.GetLunarDate(new DateTime(2024, 2, 2));
        Assert.Equal("Tết Táo Quân (23 tháng Chạp)", infoTaoQuan.SpecialDayName);

        // 17/09/2024 là 15/8 ÂL -> Tết Trung Thu
        var infoTrungThu = VietnameseLunarCalendar.GetLunarDate(new DateTime(2024, 9, 17));
        Assert.Equal("Tết Trung Thu (15/8 ÂL)", infoTrungThu.SpecialDayName);
    }

    [Fact]
    public void LunarCalendarWidgetViewModel_NoHolidayBadgeAndReminderOverlap()
    {
        var gaming = new FakeGamingModeService();
        var vm = new OmniWidget.Packs.StudyAndLocal.ViewModels.LunarCalendarWidgetViewModel(gaming);

        // Nếu có HolidayBadge thì HasReminder phải false để không chồng chéo chữ trong UI
        if (vm.HasHolidayBadge)
        {
            Assert.False(vm.HasReminder, "HasReminder phải là false khi HasHolidayBadge đã hiển thị");
            Assert.Empty(vm.ReminderText);
        }
        else if (vm.HasReminder)
        {
            Assert.False(vm.HasHolidayBadge);
            Assert.Empty(vm.HolidayBadgeText);
        }

        vm.Dispose();
    }
}
