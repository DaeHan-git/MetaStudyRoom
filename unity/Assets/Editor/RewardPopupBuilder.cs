using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public static class RewardPopupBuilder
{
    static TMP_FontAsset font;
    static readonly Color ink = new Color32(40,55,47,255);
    static readonly Color green = new Color32(72,124,96,255);
    [MenuItem("MetaStudy/Build Reward Popup")]
    public static void Build()
    {
        var page = GameObject.Find("Canvas/Page");
        var actions = GameObject.Find("UIActions");
        if (!page || !actions || page.scene.name != "Ranking") { EditorUtility.DisplayDialog("Reward", "Ranking 씬을 먼저 열어 주세요.", "OK"); return; }
        var canvas = page.transform.parent;
        if (canvas.Find("RewardPopup")) { EditorUtility.DisplayDialog("Reward", "RewardPopup이 이미 존재합니다. 기존 팝업을 보존합니다.", "OK"); return; }
        var sample = page.GetComponentInChildren<TMP_Text>(true);
        font = sample ? sample.font : TMP_Settings.defaultFontAsset;
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        var root = Make("RewardPopup",canvas); Stretch(root); Image(root,new Color32(0,0,0,128));
        var panel = Make("Panel",root); Place(panel,0,0,330,450); Image(panel,new Color32(250,251,248,255));
        Label("Title",panel,"주간 학습 보상",0,190,260,40,23);
        var close = Btn("CloseButton",panel,"×",140,190,34,34,ink,out _);
        var avatar = Make("RewardAvatar",panel); Place(avatar,0,100,110,110); var avatarImage = avatar.gameObject.AddComponent<RawImage>(); avatarImage.color=Color.white; avatarImage.raycastTarget=false;
        Label("Description",panel,"특별 보상 아바타",0,32,290,30,19);
        var time = Label("StudyTimeText",panel,"- / 30시간",0,-10,290,30,17);
        var sliderRect = Make("ProgressSlider",panel); Place(sliderRect,0,-43,270,12); Image(sliderRect,new Color32(220,229,219,255));
        var area=Make("Fill Area",sliderRect); Stretch(area); var fill=Make("Fill",area); Stretch(fill); Image(fill,green).raycastTarget=false;
        var slider=sliderRect.gameObject.AddComponent<Slider>(); slider.fillRect=fill; slider.minValue=0; slider.maxValue=1; slider.value=0; slider.interactable=false;
        var percent=Label("ProgressText",panel,"0%",0,-68,280,24,15);
        var status=Label("StatusText",panel,"학습 기록 확인 중",0,-110,290,55,16);
        var claim=Btn("ClaimButton",panel,"보상 수령하기",0,-180,270,44,green,out var claimText);
        var ui=actions.GetComponent<WeeklyRewardUI>(); if(!ui) ui=Undo.AddComponent<WeeklyRewardUI>(actions);
        var so=new SerializedObject(ui);
        Bind(so,"rewardPopup",root.gameObject); Bind(so,"closeButton",close); Bind(so,"studyTimeText",time); Bind(so,"progressSlider",slider); Bind(so,"progressText",percent); Bind(so,"statusText",status); Bind(so,"claimButton",claim); Bind(so,"claimButtonText",claimText);
        so.ApplyModifiedProperties(); root.gameObject.SetActive(false);
        Undo.CollapseUndoOperations(group); EditorSceneManager.MarkSceneDirty(page.scene); Selection.activeGameObject=root.gameObject;
        EditorUtility.DisplayDialog("Reward", "팝업 생성 및 연결 완료. RewardAvatar의 Raw Image Texture에 기존 4번째 아바타 이미지를 지정하고 씬을 저장하세요.", "OK");
    }
    static void Bind(SerializedObject so,string key,Object value){var p=so.FindProperty(key); if(p!=null)p.objectReferenceValue=value; else Debug.LogError("WeeklyRewardUI field missing: "+key);}
    static RectTransform Make(string name,Transform parent){var go=new GameObject(name,typeof(RectTransform)); Undo.RegisterCreatedObjectUndo(go,"Build Reward Popup"); go.transform.SetParent(parent,false); return (RectTransform)go.transform;}
    static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;}
    static void Place(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);}
    static Image Image(RectTransform r,Color c){var i=r.gameObject.AddComponent<Image>();i.color=c;return i;}
    static TMP_Text Label(string name,Transform parent,string text,float x,float y,float w,float h,float size){var r=Make(name,parent);Place(r,x,y,w,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();if(font)t.font=font;t.text=text;t.fontSize=size;t.alignment=TextAlignmentOptions.Center;t.color=ink;t.raycastTarget=false;return t;}
    static Button Btn(string name,Transform parent,string text,float x,float y,float w,float h,Color c,out TMP_Text label){var r=Make(name,parent);Place(r,x,y,w,h);var image=Image(r,c);var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;label=Label("Label",r,text,0,0,w,h,18);label.color=Color.white;return b;}
}
