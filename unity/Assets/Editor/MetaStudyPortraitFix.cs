using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class MetaStudyPortraitFix
{
    [MenuItem("Tools/MetaStudyRoom/Fix 1080x1920 - Current Scene")]
    static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.name != "Home" && scene.name != "Ranking" && scene.name != "Statistics")
        { Debug.LogWarning("Open Home, Ranking or Statistics first."); return; }
        Transform root = null;
        foreach (var obj in scene.GetRootGameObjects())
            if (obj.name == "Canvas") { root = obj.transform; break; }
        if (root == null || root.Find("Page") == null || root.Find("ScreenBackground") == null) return;
        var scaler = root.GetComponent<CanvasScaler>();
        if (scaler == null) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Fix portrait UI");
        Undo.RecordObject(scaler, "Canvas Scaler");
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(390, 844);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1;
        Stretch(root.Find("ScreenBackground") as RectTransform, 0, 0);
        Stretch(root.Find("Page") as RectTransform, 16, 12);
        switch (scene.name) { case "Home": Home(root); break; case "Ranking": Ranking(root); break; case "Statistics": Statistics(root); break; }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Portrait layout applied: " + scene.name + ". Inspect Game view, then save manually.");
    }
    static void Stretch(RectTransform r, float x, float y)
    {
        Undo.RecordObject(r, "Stretch UI");
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(x,y); r.offsetMax = new Vector2(-x,-y);
    }
    static void Set(Transform root, string path, float a, float b, float x, float w, float y, float h)
    {
        var r = root.Find(path) as RectTransform;
        if (r == null) { Debug.LogWarning("Missing UI: " + path); return; }
        Undo.RecordObject(r, "Responsive UI");
        r.anchorMin = new Vector2(a,1); r.anchorMax = new Vector2(b,1);
        r.pivot = new Vector2(0,1);
        r.anchoredPosition = new Vector2(x,y); r.sizeDelta = new Vector2(w,h);
    }
    static void Home(Transform root)
    {
        Set(root, "Page/TodoCard/Todo_3", 0.04716981f, 0.95911950f, 0.00000000f, 0.00000000f, -114.00000000f, 30.00000000f);
        Set(root, "Page/TodayStudyCard/Caption", 0.04716981f, 0.80188679f, 0.00000000f, 0.00000000f, -15.00000000f, 24.00000000f);
        Set(root, "Page/TodayStudyCard/Time", 0.04716981f, 0.92767296f, 0.00000000f, 0.00000000f, -47.00000000f, 51.00000000f);
        Set(root, "Page/TodoCard/Todo_4/Task", 0.08620690f, 0.99310345f, 0.00000000f, 0.00000000f, -1.00000000f, 27.00000000f);
        Set(root, "Page/TodoCard", 0.05586592f, 0.94413408f, 0.00000000f, 0.00000000f, -382.00000000f, 228.00000000f);
        Set(root, "Page/StatisticsShortcut/Label", 0.03144654f, 0.96855346f, 0.00000000f, 0.00000000f, -0.00000000f, 73.00000000f);
        Set(root, "Page/TodoCard/Todo_1", 0.04716981f, 0.95911950f, 0.00000000f, 0.00000000f, -48.00000000f, 30.00000000f);
        Set(root, "Page/TodoCard/TodoTitle", 0.04716981f, 0.67610063f, 0.00000000f, 0.00000000f, -14.00000000f, 26.00000000f);
        Set(root, "Page/TodoCard/Todo_3/Task", 0.08620690f, 0.99310345f, 0.00000000f, 0.00000000f, -1.00000000f, 27.00000000f);
        Set(root, "Page/StatisticsShortcut", 0.05586592f, 0.94413408f, 0.00000000f, 0.00000000f, -94.00000000f, 73.00000000f);
        Set(root, "Page/TodayStudyCard/ProgressTrack", 0.04716981f, 0.94654088f, 0.00000000f, 0.00000000f, -141.00000000f, 9.00000000f);
        Set(root, "Page/EnterStudyRoom", 0.08379888f, 0.91620112f, 0.00000000f, 0.00000000f, -744.00000000f, 50.00000000f);
        Set(root, "Page/EnterStudyRoom/Label", 0.03355705f, 0.96644295f, 0.00000000f, 0.00000000f, -0.00000000f, 50.00000000f);
        Set(root, "Page/TodoCard/Todo_1/Task", 0.08620690f, 0.99310345f, 0.00000000f, 0.00000000f, -1.00000000f, 27.00000000f);
        Set(root, "Page/TodayStudyCard", 0.05586592f, 0.94413408f, 0.00000000f, 0.00000000f, -187.00000000f, 178.00000000f);
        Set(root, "Page/TodayStudyCard/ProgressFill", 0.04716981f, 0.70440252f, 0.00000000f, 0.00000000f, -141.00000000f, 9.00000000f);
        Set(root, "Page/TodoCard/Todo_2", 0.04716981f, 0.95911950f, 0.00000000f, 0.00000000f, -81.00000000f, 30.00000000f);
        Set(root, "Page/TodayStudyCard/Goal", 0.04716981f, 0.89622642f, 0.00000000f, 0.00000000f, -106.00000000f, 23.00000000f);
        Set(root, "Page/TodoCard/Todo_4", 0.04716981f, 0.95911950f, 0.00000000f, 0.00000000f, -147.00000000f, 30.00000000f);
        Set(root, "Page/Divider", 0.05027933f, 0.94972067f, 0.00000000f, 0.00000000f, -70.00000000f, 1.00000000f);
        Set(root, "Page/TodoCard/Todo_2/Task", 0.08620690f, 0.99310345f, 0.00000000f, 0.00000000f, -1.00000000f, 27.00000000f);
    }
    static void Ranking(Transform root)
    {
        Set(root, "Page/Rank1/Medal", 0.09437086f, 0.09437086f, -16.50000000f, 33.00000000f, -17.00000000f, 30.00000000f);
        Set(root, "Page/Rank3/Time", 0.48344371f, 0.96357616f, 0.00000000f, 0.00000000f, -19.00000000f, 26.00000000f);
        Set(root, "Page/Rank2", 0.07821229f, 0.92178771f, 0.00000000f, 0.00000000f, -311.00000000f, 65.00000000f);
        Set(root, "Page/Divider", 0.05027933f, 0.94972067f, 0.00000000f, 0.00000000f, -70.00000000f, 1.00000000f);
        Set(root, "Page/Rank2/Medal", 0.09437086f, 0.09437086f, -16.50000000f, 33.00000000f, -17.00000000f, 30.00000000f);
        Set(root, "Page/Rank2/Time", 0.48344371f, 0.96357616f, 0.00000000f, 0.00000000f, -19.00000000f, 26.00000000f);
        Set(root, "Page/GroupDropdown", 0.07821229f, 0.92178771f, 0.00000000f, 0.00000000f, -99.00000000f, 63.00000000f);
        Set(root, "Page/Rank3", 0.07821229f, 0.92178771f, 0.00000000f, 0.00000000f, -393.00000000f, 65.00000000f);
        Set(root, "Page/Rank1/Name", 0.17218543f, 0.46357616f, 0.00000000f, 0.00000000f, -19.00000000f, 26.00000000f);
        Set(root, "Page/Rank3/Medal", 0.09437086f, 0.09437086f, -16.50000000f, 33.00000000f, -17.00000000f, 30.00000000f);
        Set(root, "Page/WeekTab/Label", 0.06993007f, 0.93006993f, 0.00000000f, 0.00000000f, -0.00000000f, 28.00000000f);
        Set(root, "Page/Reward", 0.07821229f, 0.92178771f, 0.00000000f, 0.00000000f, -691.00000000f, 64.00000000f);
        Set(root, "Page/Reward/Label", 0.03311258f, 0.96688742f, 0.00000000f, 0.00000000f, -0.00000000f, 64.00000000f);
        Set(root, "Page/GroupDropdown/Label", 0.03311258f, 0.96688742f, 0.00000000f, 0.00000000f, -0.00000000f, 63.00000000f);
        Set(root, "Page/Rank1/Time", 0.48344371f, 0.96357616f, 0.00000000f, 0.00000000f, -19.00000000f, 26.00000000f);
        Set(root, "Page/MonthTab/Label", 0.07042254f, 0.92957746f, 0.00000000f, 0.00000000f, -0.00000000f, 28.00000000f);
        Set(root, "Page/MonthTab", 0.52513966f, 0.92178771f, 0.00000000f, 0.00000000f, -188.00000000f, 28.00000000f);
        Set(root, "Page/Rank3/Name", 0.17218543f, 0.46357616f, 0.00000000f, 0.00000000f, -19.00000000f, 26.00000000f);
        Set(root, "Page/WeekTab", 0.07821229f, 0.47765363f, 0.00000000f, 0.00000000f, -188.00000000f, 28.00000000f);
        Set(root, "Page/Rank2/Name", 0.17218543f, 0.46357616f, 0.00000000f, 0.00000000f, -19.00000000f, 26.00000000f);
        Set(root, "Page/Rank1", 0.07821229f, 0.92178771f, 0.00000000f, 0.00000000f, -229.00000000f, 65.00000000f);
    }
    static void Statistics(Transform root)
    {
        Set(root, "Page/StudyDot40", 0.73603352f, 0.73603352f, -2.50000000f, 5.00000000f, -573.00000000f, 5.00000000f);
        Set(root, "Page/Divider", 0.05027933f, 0.94972067f, 0.00000000f, 0.00000000f, -70.00000000f, 1.00000000f);
        Set(root, "Page/Weekday5", 0.68715084f, 0.78491620f, 0.00000000f, 0.00000000f, -282.00000000f, 24.00000000f);
        Set(root, "Page/Day27", 0.80726257f, 0.90502793f, 0.00000000f, 0.00000000f, -454.00000000f, 22.00000000f);
        Set(root, "Page/Day17", 0.44692737f, 0.54469274f, 0.00000000f, 0.00000000f, -406.00000000f, 22.00000000f);
        Set(root, "Page/StudyDot9", 0.37569832f, 0.37569832f, -2.50000000f, 5.00000000f, -381.00000000f, 5.00000000f);
        Set(root, "Page/Day28", 0.08659218f, 0.18435754f, 0.00000000f, 0.00000000f, -502.00000000f, 22.00000000f);
        Set(root, "Page/Day20", 0.80726257f, 0.90502793f, 0.00000000f, 0.00000000f, -406.00000000f, 22.00000000f);
        Set(root, "Page/Day3", 0.44692737f, 0.54469274f, 0.00000000f, 0.00000000f, -310.00000000f, 22.00000000f);
        Set(root, "Page/Bar4", 0.57821229f, 0.64245810f, 0.00000000f, 0.00000000f, -766.00000000f, 18.00000000f);
        Set(root, "Page/Day16", 0.32681564f, 0.42458101f, 0.00000000f, 0.00000000f, -406.00000000f, 22.00000000f);
        Set(root, "Page/Day31", 0.44692737f, 0.54469274f, 0.00000000f, 0.00000000f, -502.00000000f, 22.00000000f);
        Set(root, "Page/StudyDot6", 0.85614525f, 0.85614525f, -2.50000000f, 5.00000000f, -333.00000000f, 5.00000000f);
        Set(root, "Page/Day13", 0.80726257f, 0.90502793f, 0.00000000f, 0.00000000f, -358.00000000f, 22.00000000f);
        Set(root, "Page/Day26", 0.68715084f, 0.78491620f, 0.00000000f, 0.00000000f, -454.00000000f, 22.00000000f);
        Set(root, "Page/Day12", 0.68715084f, 0.78491620f, 0.00000000f, 0.00000000f, -358.00000000f, 22.00000000f);
        Set(root, "Page/Day21", 0.08659218f, 0.18435754f, 0.00000000f, 0.00000000f, -454.00000000f, 22.00000000f);
        Set(root, "Page/Weekday6", 0.80726257f, 0.90502793f, 0.00000000f, 0.00000000f, -282.00000000f, 24.00000000f);
        Set(root, "Page/Weekday4", 0.56703911f, 0.66480447f, 0.00000000f, 0.00000000f, -282.00000000f, 24.00000000f);
        Set(root, "Page/SelectedDate/DateRecord", 0.04276316f, 0.98026316f, 0.00000000f, 0.00000000f, -19.00000000f, 25.00000000f);
        Set(root, "Page/StudyDot3", 0.49581006f, 0.49581006f, -2.50000000f, 5.00000000f, -333.00000000f, 5.00000000f);
        Set(root, "Page/Day34", 0.80726257f, 0.90502793f, 0.00000000f, 0.00000000f, -502.00000000f, 22.00000000f);
        Set(root, "Page/Day23", 0.32681564f, 0.42458101f, 0.00000000f, 0.00000000f, -454.00000000f, 22.00000000f);
        Set(root, "Page/Day11", 0.56703911f, 0.66480447f, 0.00000000f, 0.00000000f, -358.00000000f, 22.00000000f);
        Set(root, "Page/StudyDot19", 0.73603352f, 0.73603352f, -2.50000000f, 5.00000000f, -429.00000000f, 5.00000000f);
        Set(root, "Page/StudyDot23", 0.37569832f, 0.37569832f, -2.50000000f, 5.00000000f, -477.00000000f, 5.00000000f);
        Set(root, "Page/StudyDot33", 0.73603352f, 0.73603352f, -2.50000000f, 5.00000000f, -525.00000000f, 5.00000000f);
        Set(root, "Page/Day33", 0.68715084f, 0.78491620f, 0.00000000f, 0.00000000f, -502.00000000f, 22.00000000f);
        Set(root, "Page/Day14", 0.08659218f, 0.18435754f, 0.00000000f, 0.00000000f, -406.00000000f, 22.00000000f);
        Set(root, "Page/Day32", 0.56703911f, 0.66480447f, 0.00000000f, 0.00000000f, -502.00000000f, 22.00000000f);
        Set(root, "Page/PrevMonth", 0.14245810f, 0.14245810f, -18.00000000f, 36.00000000f, -237.00000000f, 38.00000000f);
        Set(root, "Page/Summary/Week", 0.05345912f, 0.93396226f, 0.00000000f, 0.00000000f, -66.00000000f, 22.00000000f);
        Set(root, "Page/Summary/Today", 0.05345912f, 0.93396226f, 0.00000000f, 0.00000000f, -24.00000000f, 33.00000000f);
        Set(root, "Page/Weekday1", 0.20670391f, 0.30446927f, 0.00000000f, 0.00000000f, -282.00000000f, 24.00000000f);
        Set(root, "Page/Day1", 0.20670391f, 0.30446927f, 0.00000000f, 0.00000000f, -310.00000000f, 22.00000000f);
        Set(root, "Page/WeeklyTitle", 0.07541899f, 0.77374302f, 0.00000000f, 0.00000000f, -696.00000000f, 24.00000000f);
        Set(root, "Page/Weekday0", 0.08659218f, 0.18435754f, 0.00000000f, 0.00000000f, -282.00000000f, 24.00000000f);
        Set(root, "Page/Weekday2", 0.32681564f, 0.42458101f, 0.00000000f, 0.00000000f, -282.00000000f, 24.00000000f);
        Set(root, "Page/Day5", 0.68715084f, 0.78491620f, 0.00000000f, 0.00000000f, -310.00000000f, 22.00000000f);
        Set(root, "Page/Day25", 0.56703911f, 0.66480447f, 0.00000000f, 0.00000000f, -454.00000000f, 22.00000000f);
        Set(root, "Page/Bar0", 0.13128492f, 0.19553073f, 0.00000000f, 0.00000000f, -779.00000000f, 5.00000000f);
        Set(root, "Page/Month", 0.05586592f, 0.94413408f, 0.00000000f, 0.00000000f, -239.00000000f, 35.00000000f);
        Set(root, "Page/Day35", 0.08659218f, 0.18435754f, 0.00000000f, 0.00000000f, -550.00000000f, 22.00000000f);
        Set(root, "Page/Bar1", 0.24301676f, 0.30726257f, 0.00000000f, 0.00000000f, -764.00000000f, 20.00000000f);
        Set(root, "Page/Day41", 0.80726257f, 0.90502793f, 0.00000000f, 0.00000000f, -550.00000000f, 22.00000000f);
        Set(root, "Page/Day4", 0.56703911f, 0.66480447f, 0.00000000f, 0.00000000f, -310.00000000f, 22.00000000f);
        Set(root, "Page/Day9", 0.32681564f, 0.42458101f, 0.00000000f, 0.00000000f, -358.00000000f, 22.00000000f);
        Set(root, "Page/Day8", 0.20670391f, 0.30446927f, 0.00000000f, 0.00000000f, -358.00000000f, 22.00000000f);
        Set(root, "Page/Day2", 0.32681564f, 0.42458101f, 0.00000000f, 0.00000000f, -310.00000000f, 22.00000000f);
        Set(root, "Page/Day18", 0.56703911f, 0.66480447f, 0.00000000f, 0.00000000f, -406.00000000f, 22.00000000f);
        Set(root, "Page/Day22", 0.20670391f, 0.30446927f, 0.00000000f, 0.00000000f, -454.00000000f, 22.00000000f);
        Set(root, "Page/Day30", 0.32681564f, 0.42458101f, 0.00000000f, 0.00000000f, -502.00000000f, 22.00000000f);
        Set(root, "Page/Bar2", 0.35474860f, 0.41899441f, 0.00000000f, 0.00000000f, -746.00000000f, 38.00000000f);
        Set(root, "Page/StudyDot37", 0.37569832f, 0.37569832f, -2.50000000f, 5.00000000f, -573.00000000f, 5.00000000f);
        Set(root, "Page/NextMonth", 0.86033520f, 0.86033520f, -18.00000000f, 36.00000000f, -237.00000000f, 38.00000000f);
        Set(root, "Page/Bar5", 0.68994413f, 0.75418994f, 0.00000000f, 0.00000000f, -750.00000000f, 34.00000000f);
        Set(root, "Page/Bar6", 0.80167598f, 0.86592179f, 0.00000000f, 0.00000000f, -736.00000000f, 48.00000000f);
        Set(root, "Page/Day7", 0.08659218f, 0.18435754f, 0.00000000f, 0.00000000f, -358.00000000f, 22.00000000f);
        Set(root, "Page/Day36", 0.20670391f, 0.30446927f, 0.00000000f, 0.00000000f, -550.00000000f, 22.00000000f);
        Set(root, "Page/SelectedDate", 0.07541899f, 0.92458101f, 0.00000000f, 0.00000000f, -616.00000000f, 62.00000000f);
        Set(root, "Page/Day39", 0.56703911f, 0.66480447f, 0.00000000f, 0.00000000f, -550.00000000f, 22.00000000f);
        Set(root, "Page/StudyDot16", 0.37569832f, 0.37569832f, -2.50000000f, 5.00000000f, -429.00000000f, 5.00000000f);
        Set(root, "Page/Day0", 0.08659218f, 0.18435754f, 0.00000000f, 0.00000000f, -310.00000000f, 22.00000000f);
        Set(root, "Page/StudyDot12", 0.73603352f, 0.73603352f, -2.50000000f, 5.00000000f, -381.00000000f, 5.00000000f);
        Set(root, "Page/Day19", 0.68715084f, 0.78491620f, 0.00000000f, 0.00000000f, -406.00000000f, 22.00000000f);
        Set(root, "Page/StudyDot26", 0.73603352f, 0.73603352f, -2.50000000f, 5.00000000f, -477.00000000f, 5.00000000f);
        Set(root, "Page/Day38", 0.44692737f, 0.54469274f, 0.00000000f, 0.00000000f, -550.00000000f, 22.00000000f);
        Set(root, "Page/StudyDot30", 0.37569832f, 0.37569832f, -2.50000000f, 5.00000000f, -525.00000000f, 5.00000000f);
        Set(root, "Page/Bar3", 0.46648045f, 0.53072626f, 0.00000000f, 0.00000000f, -731.00000000f, 53.00000000f);
        Set(root, "Page/Summary", 0.05586592f, 0.94413408f, 0.00000000f, 0.00000000f, -103.00000000f, 115.00000000f);
        Set(root, "Page/Day15", 0.20670391f, 0.30446927f, 0.00000000f, 0.00000000f, -406.00000000f, 22.00000000f);
        Set(root, "Page/Day37", 0.32681564f, 0.42458101f, 0.00000000f, 0.00000000f, -550.00000000f, 22.00000000f);
        Set(root, "Page/Day29", 0.20670391f, 0.30446927f, 0.00000000f, 0.00000000f, -502.00000000f, 22.00000000f);
        Set(root, "Page/Day6", 0.80726257f, 0.90502793f, 0.00000000f, 0.00000000f, -310.00000000f, 22.00000000f);
        Set(root, "Page/ChartBackground", 0.07541899f, 0.92458101f, 0.00000000f, 0.00000000f, -724.00000000f, 70.00000000f);
        Set(root, "Page/Day10", 0.44692737f, 0.54469274f, 0.00000000f, 0.00000000f, -358.00000000f, 22.00000000f);
        Set(root, "Page/Weekday3", 0.44692737f, 0.54469274f, 0.00000000f, 0.00000000f, -282.00000000f, 24.00000000f);
        Set(root, "Page/Day24", 0.44692737f, 0.54469274f, 0.00000000f, 0.00000000f, -454.00000000f, 22.00000000f);
        Set(root, "Page/Day40", 0.68715084f, 0.78491620f, 0.00000000f, 0.00000000f, -550.00000000f, 22.00000000f);
    }
}
