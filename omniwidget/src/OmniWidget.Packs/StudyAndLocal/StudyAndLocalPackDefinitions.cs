using System;
using System.Collections.Generic;
using OmniWidget.Core.Models;
using OmniWidget.Packs.StudyAndLocal.ViewModels;
using OmniWidget.Packs.StudyAndLocal.Views;
using OmniWidget.Store.Catalog;

namespace OmniWidget.Packs.StudyAndLocal;

public class LunarCalendarDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.studylocal.lunarcalendar";
    public string PackId => StoreAddOnIds.StudyAndLocalPack;
    public string DisplayName => "Lịch Âm Việt Nam";
    public string Description => "Lịch vạn niên hiển thị ngày âm lịch, Can Chi, 24 Tiết khí và đếm ngược Tết/Rằm hoàn toàn offline.";
    public WidgetSize DefaultSize => WidgetSize.MediumSquare;
    public WidgetSize SupportedSizes => WidgetSize.MediumSquare | WidgetSize.Large;
    public Type ViewType => typeof(LunarCalendarWidgetView);
    public Type ViewModelType => typeof(LunarCalendarWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class DeadlineCountdownDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.studylocal.deadline";
    public string PackId => StoreAddOnIds.StudyAndLocalPack;
    public string DisplayName => "Đếm Ngược Deadline";
    public string Description => "Đồng hồ đếm ngược từng ngày, giờ đến kỳ thi, hạn nộp đồ án kèm cảnh báo mức độ khẩn cấp theo màu sắc.";
    public WidgetSize DefaultSize => WidgetSize.Medium;
    public WidgetSize SupportedSizes => WidgetSize.Medium | WidgetSize.Large;
    public Type ViewType => typeof(DeadlineCountdownWidgetView);
    public Type ViewModelType => typeof(DeadlineCountdownWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class StudentScheduleDefinition : IWidgetDefinition
{
    public string Id => "omniwidget.studylocal.schedule";
    public string PackId => StoreAddOnIds.StudyAndLocalPack;
    public string DisplayName => "Thời Khóa Biểu Sinh Viên";
    public string Description => "Xem nhanh lịch học theo từng thứ trong tuần, tự động nhận diện và làm nổi bật ca học đang diễn ra hoặc sắp tới.";
    public WidgetSize DefaultSize => WidgetSize.Large;
    public WidgetSize SupportedSizes => WidgetSize.Large;
    public Type ViewType => typeof(StudentScheduleWidgetView);
    public Type ViewModelType => typeof(StudentScheduleWidgetViewModel);
    public bool RequiresNetwork => false;
}

public class StudyAndLocalPackModule : IWidgetPack
{
    public string PackId => StoreAddOnIds.StudyAndLocalPack;
    public string DisplayName => "Study & Local Pack (Tiện Ích Học Tập & Bản Địa)";
    public string Description => "Bộ 3 widget chủ lực dành cho học sinh, sinh viên và người dùng Việt Nam: Lịch Âm vạn niên, Đếm ngược Deadline và Thời khóa biểu.";
    public bool IsFree => false;
    public string StoreAddOnId => StoreAddOnIds.StudyAndLocalPack;

    public IReadOnlyList<IWidgetDefinition> Widgets { get; } = new List<IWidgetDefinition>
    {
        new LunarCalendarDefinition(),
        new DeadlineCountdownDefinition(),
        new StudentScheduleDefinition()
    };
}
