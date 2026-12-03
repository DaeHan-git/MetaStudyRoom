using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MetaStudyStatisticsBinder : MonoBehaviour
{
    [Tooltip("For UI testing only. Turn off before connecting real data.")]
    public bool useDemoData = false;
    [Tooltip("Daily goal in minutes for Home progress.")]
    public int dailyGoalMinutes = 180;
    public bool isStatisticsScene;
    public bool isHomeScene;

    Transform page;
    DateTime displayedMonth;
    DateTime selectedDate;
    float lastPageWidth = -1f;

    void LateUpdate()
    {
        if (page == null) return;
        float width = ((RectTransform)page).rect.width;
        if (width <= 0 || Mathf.Abs(width - lastPageWidth) < .1f) return;
        lastPageWidth = width;
        Refresh();
    }
    static readonly Color Ink = new Color32(23, 34, 56, 255);
    static readonly Color Muted = new Color32(125, 138, 146, 255);
    static readonly Color Green = new Color32(72, 124, 96, 255);

    async void Start()
    {
        page = GameObject.Find("Canvas/Page")?.transform;
        if (page == null)
        {
            Debug.LogWarning("MetaStudy: Canvas/Page not found");
            return;
        }

        useDemoData = false;
        DateTime today = StudyRecordStore.Today;
        displayedMonth = new DateTime(today.Year, today.Month, 1);
        selectedDate = today;

        await ReloadStudyRecordsAsync();
    }

    public async void ReloadStudyRecords()
    {
        await ReloadStudyRecordsAsync();
    }

    private async System.Threading.Tasks.Task ReloadStudyRecordsAsync()
    {
        try
        {
            await StudyRecordStore.LoadAsync();
            if (this == null) return;
            Refresh();
            Debug.Log("[Statistics] Firebase records loaded");
        }
        catch (Exception e)
        {
            if (this == null) return;
            Debug.LogError("[Statistics] Firebase load failed: " + e.Message);
        }
    }

    public void Refresh()
    {
        if (page == null || !StudyRecordStore.IsLoaded) return;
        if (isHomeScene) RefreshHome();
        if (isStatisticsScene) RefreshStatistics();
    }
    static string Duration(int seconds)
    {
        int minutes = seconds / 60;
        return $"{minutes / 60}시간 {minutes % 60}분";
    }
    TMP_Text Label(Transform parent, string name) => parent.Find(name)?.GetComponent<TMP_Text>();
    void SetLabel(Transform parent, string name, string text)
    {
        var label = Label(parent, name);
        if (label != null) label.text = text;
    }
    void RefreshHome()
    {
        Transform card = page.Find("TodayStudyCard");
        if (card == null) return;
        int seconds = StudyRecordStore.SecondsOn(StudyRecordStore.Today);
        int goal = Mathf.Max(1, dailyGoalMinutes) * 60;
        int percent = Mathf.RoundToInt(100f * seconds / goal);
        TimeSpan t = TimeSpan.FromSeconds(seconds);
        SetLabel(card, "Time", $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}");
        SetLabel(card, "Goal", $"목표 {Duration(goal)} · {percent}% 달성");
        RectTransform track = card.Find("ProgressTrack") as RectTransform;
        RectTransform fill = card.Find("ProgressFill") as RectTransform;
        if (track != null && fill != null)
        {
            float width = track.rect.width * Mathf.Clamp01((float)seconds / goal);
            fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }
    }
    // Reposition existing Summary text without regenerating or replacing the scene.
    void UpdateSummaryLayout(Transform summary, int studySeconds)
    {
        TMP_Text dateText = Label(summary, "Today");
        TMP_Text weekText = Label(summary, "Week");

        if (dateText != null)
        {
            RectTransform r = dateText.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(19f, 16f);
            r.sizeDelta = new Vector2(155f, 40f);
            dateText.alignment = TextAlignmentOptions.MidlineLeft;
            dateText.fontSize = 22f;
            dateText.fontStyle = FontStyles.Bold;
            dateText.color = Green;
            dateText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        if (weekText != null)
        {
            RectTransform r = weekText.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(19f, -25f);
            r.sizeDelta = new Vector2(170f, 26f);
            weekText.alignment = TextAlignmentOptions.MidlineLeft;
            weekText.fontSize = 11f;
            weekText.fontStyle = FontStyles.Normal;
            weekText.color = Muted;
            weekText.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // The right-hand text is a separate TMP object, centered in the right half.
        Transform existing = summary.Find("SelectedStudyDuration");
        TMP_Text durationText;
        if (existing == null)
        {
            GameObject go = new GameObject("SelectedStudyDuration", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(summary, false);
            durationText = go.GetComponent<TextMeshProUGUI>();
        }
        else
        {
            durationText = existing.GetComponent<TMP_Text>();
            if (durationText == null) durationText = existing.gameObject.AddComponent<TextMeshProUGUI>();
        }

        if (dateText != null && dateText.font != null) durationText.font = dateText.font;
        RectTransform right = durationText.rectTransform;
        right.anchorMin = right.anchorMax = new Vector2(0.75f, 0.5f);
        right.pivot = new Vector2(0.5f, 0.5f);
        right.anchoredPosition = Vector2.zero;
        right.sizeDelta = new Vector2(175f, 55f);
        durationText.alignment = TextAlignmentOptions.Center;
        durationText.fontSize = 23f;
        durationText.fontStyle = FontStyles.Bold;
        durationText.color = new Color32(39, 92, 65, 255);
        durationText.raycastTarget = false;
        durationText.textWrappingMode = TextWrappingModes.NoWrap;
        int totalMinutes = Mathf.Max(0, studySeconds / 60);
        durationText.text = totalMinutes >= 60
            ? $"{totalMinutes / 60}시간 {totalMinutes % 60}분"
            : $"{totalMinutes}분";
    }

    void RefreshStatistics()
    {
        Transform summary = page.Find("Summary");
        if (summary != null)
        {
            // Left: selected date and weekly total. Right: bold, centered study duration.
            SetLabel(summary, "Today", selectedDate.ToString("M월 d일"));
            DateTime monday = selectedDate.AddDays(-((int)selectedDate.DayOfWeek + 6) % 7);
            SetLabel(summary, "Week", "선택한 주 " + Duration(StudyRecordStore.SecondsBetween(monday, monday.AddDays(6))));
            UpdateSummaryLayout(summary, StudyRecordStore.SecondsOn(selectedDate));
        }
        SetLabel(page, "Month", displayedMonth.ToString("yyyy년 M월"));
        DateTime gridStart = displayedMonth.AddDays(-(int)displayedMonth.DayOfWeek);
        for (int i = 0; i < 42; i++)
        {
            DateTime date = gridStart.AddDays(i);
            Transform cell = page.Find("Day" + i);
            if (cell == null) continue;
            var text = cell.GetComponent<TMP_Text>();
            if (text != null)
            {
                text.text = date.Day.ToString();
                text.color = date.Month == displayedMonth.Month ? (date.Date == selectedDate.Date ? Green : Ink) : Muted;
                text.fontStyle = date.Date == selectedDate.Date ? FontStyles.Bold : FontStyles.Normal;
                text.raycastTarget = true;
            }
            var button = cell.GetComponent<Button>();
            if (button == null) button = cell.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.RemoveAllListeners();
            DateTime captured = date;
            button.onClick.AddListener(() => { selectedDate = captured; displayedMonth = new DateTime(captured.Year, captured.Month, 1); Refresh(); });
            Transform dot = cell.Find("StudyDot" + i) ?? page.Find("StudyDot" + i);
            if (dot == null) dot = CreateDot(i, cell);
            LayoutDot(dot, cell);
            UpdateSelectionRing(cell, date.Date == selectedDate.Date);
            dot.gameObject.SetActive(date.Month == displayedMonth.Month && StudyRecordStore.SecondsOn(date) > 0);
        }
        // The selected date/time is now shown in Summary; remove the duplicate block.
        Transform selected = page.Find("SelectedDate");
        if (selected != null) selected.gameObject.SetActive(false);
        RefreshBars();
    }
    Transform CreateDot(int index, Transform dayCell)
    {
        var go = new GameObject("StudyDot" + index, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(page, false);
        var image = go.GetComponent<Image>();
        image.color = Green;
        image.raycastTarget = false;
        return go.transform;
    }

    void LayoutDot(Transform dot, Transform cell)
    {
        var r = (RectTransform)dot;
        r.SetParent(cell, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
        r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(0f, -1f);
        r.sizeDelta = new Vector2(5f, 5f);
    }

    static Sprite ringSprite;
    static Sprite GetRingSprite()
    {
        if (ringSprite != null) return ringSprite;
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f));
                float alpha = Mathf.Clamp01(30f - d) * Mathf.Clamp01(d - 26f);
                tex.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
        tex.Apply();
        ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
        return ringSprite;
    }

    void UpdateSelectionRing(Transform cell, bool selected)
    {
        Transform existing = cell.Find("SelectionRing");
        if (existing == null && !selected) return;
        if (existing == null)
        {
            var go = new GameObject("SelectionRing", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(cell, false);
            existing = go.transform;
            var image = go.GetComponent<Image>();
            image.sprite = GetRingSprite();
            image.color = Green;
            image.raycastTarget = false;
            var r = (RectTransform)existing;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
            r.anchoredPosition = Vector2.zero;
            r.sizeDelta = new Vector2(26f, 26f);
        }
        existing.gameObject.SetActive(selected);
    }

    // Positions use normalized horizontal anchors and fixed vertical design units.
    static void Place(RectTransform r, float x, float y, float width, float height, Vector2 pivot)
    {
        r.anchorMin = r.anchorMax = new Vector2(x, 1f);
        r.pivot = pivot;
        r.anchoredPosition = new Vector2(0f, -y);
        r.sizeDelta = new Vector2(width, height);
    }

    // Graph labels are generated at runtime, so the existing scene layout stays unchanged.
    TMP_Text GetOrCreateGraphLabel(string objectName, TMP_Text fontReference, float fontSize)
    {
        Transform existing = page.Find(objectName);
        TMP_Text label;
        if (existing != null)
        {
            label = existing.GetComponent<TMP_Text>();
            if (label == null) label = existing.gameObject.AddComponent<TextMeshProUGUI>();
        }
        else
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(page, false);
            label = go.GetComponent<TextMeshProUGUI>();
        }
        if (fontReference != null && fontReference.font != null) label.font = fontReference.font;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Ink;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        var rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(54f, 30f);
        return label;
    }

    void RefreshBars()
    {
        // Graph begins directly below the last calendar row (no SelectedDate panel).
        const float graphTop = 626f;
        const float graphBottom = 777f;
        const float graphHeight = graphBottom - graphTop;

        float pageWidth = ((RectTransform)page).rect.width;
        const float left = 48f / 358f;
        const float right = 331f / 358f;
        float slot = (right - left) / 7f;
        var title = page.Find("WeeklyTitle") as RectTransform;
        if (title != null)
        {
            Place(title, 27f / 358f, 584f, pageWidth * 304f / 358f, 24f, new Vector2(0, 1));
        }
        var background = page.Find("ChartBackground") as RectTransform;
        if (background != null)
        {
            Place(background, left, 616f, pageWidth * (right - left), 169f, new Vector2(0, 1));
            background.SetAsFirstSibling();
        }

        DateTime monday = selectedDate.AddDays(-((int)selectedDate.DayOfWeek + 6) % 7);
        int[] seconds = new int[7];
        int maxMinutes = 0;
        for (int i = 0; i < 7; i++)
        {
            seconds[i] = StudyRecordStore.SecondsOn(monday.AddDays(i));
            maxMinutes = Math.Max(maxMinutes, Mathf.CeilToInt(seconds[i] / 60f));
        }
        int tickStep = Mathf.Max(30, Mathf.CeilToInt(maxMinutes / 3f / 30f) * 30);
        int axisMaxMinutes = tickStep * 3;
        TMP_Text reference = Label(page, "WeeklyTitle") ?? Label(page, "Month");

        // Left Y-axis, minutes only. No labels above bars.
        for (int tick = 0; tick <= 3; tick++)
        {
            TMP_Text axisLabel = GetOrCreateGraphLabel("GraphAxisMinute" + tick, reference, 9f);
            axisLabel.gameObject.SetActive(true);
            axisLabel.text = (tick * tickStep) + "분";
            axisLabel.color = Muted;
            axisLabel.alignment = TextAlignmentOptions.Right;
            axisLabel.rectTransform.sizeDelta = new Vector2(42f, 18f);
            Place(axisLabel.rectTransform, left - 6f / pageWidth, graphBottom - graphHeight * tick / 3f, 42f, 18f, new Vector2(1, .5f));
        }

        for (int i = 0; i < 7; i++)
        {
            var bar = page.Find("Bar" + i) as RectTransform;
            if (bar == null) continue;
            float height = graphHeight * seconds[i] / (axisMaxMinutes * 60f);
            float barX = left + (i + .5f) * slot;
            Place(bar, barX, graphBottom, Mathf.Min(26f, pageWidth * slot * .65f), height, new Vector2(.5f, 0));
            bar.gameObject.SetActive(height > 0f);
            bar.SetAsLastSibling();

            TMP_Text dateLabel = GetOrCreateGraphLabel("GraphDate" + i, reference, 10f);
            dateLabel.gameObject.SetActive(true);
            dateLabel.text = monday.AddDays(i).ToString("M/d");
            dateLabel.rectTransform.sizeDelta = new Vector2(36f, 18f);
            Place(dateLabel.rectTransform, barX, 800f, pageWidth * slot, 18f, new Vector2(.5f, .5f));
            dateLabel.color = Muted;

            Transform oldDuration = page.Find("GraphDuration" + i);
            if (oldDuration != null) oldDuration.gameObject.SetActive(false);
        }
        SetLabel(page, "WeeklyTitle", $"{monday:M월 d일}~{monday.AddDays(6):M월 d일} 공부 시간");
    }
    public void PreviousMonth() { displayedMonth = displayedMonth.AddMonths(-1); selectedDate = displayedMonth; Refresh(); }
    public void NextMonth() { displayedMonth = displayedMonth.AddMonths(1); selectedDate = displayedMonth; Refresh(); }
    public void AddTestThirtyMinutes() { Debug.LogWarning("Demo study records are disabled."); }
}
