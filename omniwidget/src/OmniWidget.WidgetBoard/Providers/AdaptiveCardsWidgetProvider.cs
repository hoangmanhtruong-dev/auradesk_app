namespace OmniWidget.WidgetBoard.Providers;

public interface IOmniWidgetBoardProvider
{
    string GenerateAdaptiveCardJson(string widgetId);
}

public class AdaptiveCardsWidgetProvider : IOmniWidgetBoardProvider
{
    public string GenerateAdaptiveCardJson(string widgetId) => widgetId switch
    {
        "omniwidget.base.clock" => """
        {
            "type": "AdaptiveCard",
            "version": "1.5",
            "body": [
                {
                    "type": "TextBlock",
                    "text": "OmniWidget Fluent Clock",
                    "weight": "Bolder",
                    "size": "Medium"
                },
                {
                    "type": "TextBlock",
                    "text": "${time}",
                    "size": "ExtraLarge",
                    "weight": "Bolder",
                    "horizontalAlignment": "Center"
                }
            ]
        }
        """,
        "omniwidget.studylocal.lunarcalendar" => """
        {
            "type": "AdaptiveCard",
            "version": "1.5",
            "body": [
                {
                    "type": "TextBlock",
                    "text": "Lịch Âm Việt Nam",
                    "weight": "Bolder"
                },
                {
                    "type": "TextBlock",
                    "text": "Hôm nay: ${lunarDate} - Năm Giáp Thìn",
                    "wrap": true
                }
            ]
        }
        """,
        _ => """
        {
            "type": "AdaptiveCard",
            "version": "1.5",
            "body": [
                {
                    "type": "TextBlock",
                    "text": "OmniWidget Windows 11",
                    "weight": "Bolder"
                }
            ]
        }
        """
    };
}
