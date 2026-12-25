using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-200)]
public sealed class RunMenu : MonoBehaviour
{
    enum Mode { Home, Running, Pause, Finish }
    Mode mode;
    static bool retry;
    bool dragging, reloading;
    double elapsed;
    int best, final, oldTick = -1;
    string clock = "00:00.00";
    GUIStyle text;
    Vector2 pointer;
    float scale, left, top;
    public bool Playing => mode == Mode.Running && !reloading;
    public float Sensitivity { get; private set; }
    const string SensKey = "SkyRun.Mouse", BestKey = "SkyRun.Best";
    static readonly Color mint = new Color32(89,244,212,255);
    static readonly Color coral = new Color32(255,133,95,255);
    static readonly Color ink = new Color32(8,21,39,255);
    static readonly Color soft = new Color32(178,203,218,255);
    static readonly Color slab = new Color32(29,51,74,245);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetGame() => retry = false;

    PlayerController runner;
    void Awake()
    {
        Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensKey,1f),0.1f,3f);
        best = PlayerPrefs.GetInt(BestKey,0);
        runner=GetComponent<PlayerController>();
        RoutePlatform.BeginCourse();
        SetMode(retry ? Mode.Running : Mode.Home);
        retry = false;
    }

    void SetMode(Mode next)
    {
        if (mode == Mode.Pause) SaveSensitivity();
        mode = next;
        dragging = false;
        Time.timeScale = Playing ? 1f : 0f;
        Cursor.lockState = Playing ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !Playing;
    }

    void SaveSensitivity()
    {
        PlayerPrefs.SetFloat(SensKey,Sensitivity);
        PlayerPrefs.Save();
    }

    void Reload(bool play)
    {
        if (reloading) return;
        SaveSensitivity();
        retry = play;
        reloading = true;
        Time.timeScale = 1;
        SceneManager.LoadScene(gameObject.scene.name);
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && Playing) SetMode(Mode.Pause);
    }
    void OnApplicationQuit() => SaveSensitivity();
    void OnDestroy() { RoutePlatform.ReleaseMaterials(); Time.timeScale = 1; }
    static string FormatTime(int t) => $"{t/6000:00}:{t/100%60:00}.{t%100:00}";

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (!Playing || hit.normal.y < .85f || hit.collider.name != "B_Finish") return;
        final = Mathf.Max(1,(int)(elapsed*100));
        if (best == 0 || final < best) {
            best = final;
            PlayerPrefs.SetInt(BestKey,best);
            PlayerPrefs.Save();
        }
        SetMode(Mode.Finish);
    }

    void LayoutScreen()
    {
        scale = Mathf.Max(.01f, Mathf.Min(Screen.width/1280f,Screen.height/720f));
        left = (Screen.width-1280*scale)*.5f;
        top = (Screen.height-720*scale)*.5f;
    }

    void Update()
    {
        if (reloading) return;
        var k = Keyboard.current;
        bool escape = (k != null && k.escapeKey.wasPressedThisFrame)
            || (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame);
        bool enter = k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
        if (mode != Mode.Home && k != null && k.rKey.wasPressedThisFrame) { Reload(true); return; }
        if (Playing) {
            if (escape) { SetMode(Mode.Pause); return; }
            elapsed += Time.deltaTime;
            int tick = (int)(elapsed*100);
            if (tick != oldTick) { oldTick = tick; clock = FormatTime(tick); }
            return;
        }
        LayoutScreen();
        var m = Mouse.current;
        bool click = m != null && m.leftButton.wasPressedThisFrame;
        if (m != null) {
            Vector2 p = m.position.ReadValue();
            pointer = new Vector2((p.x-left)/scale,(Screen.height-p.y-top)/scale);
        }
        if (mode == Mode.Home) {
            if (enter || (click && Home(0).Contains(pointer))) SetMode(Mode.Running);
            else if (click && Home(1).Contains(pointer)) {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        } else if (mode == Mode.Pause) {
            if (escape || enter || (click && Action(0).Contains(pointer))) { SetMode(Mode.Running); return; }
            if (click && Action(1).Contains(pointer)) { Reload(true); return; }
            if (click && Action(2).Contains(pointer)) { Reload(false); return; }
            if (click && new Rect(438,282,404,45).Contains(pointer)) dragging = true;
            if (dragging) {
                Sensitivity = Mathf.Round(Mathf.Lerp(.1f,3f,(pointer.x-450)/380)*100)/100;
                if (m == null || !m.leftButton.isPressed) { dragging=false; SaveSensitivity(); }
            }
            if (k != null) {
                if (k.leftArrowKey.wasPressedThisFrame) Sensitivity=Mathf.Max(.1f,Sensitivity-.05f);
                if (k.rightArrowKey.wasPressedThisFrame) Sensitivity=Mathf.Min(3f,Sensitivity+.05f);
            }
        } else {
            if (enter || (click && Action(0).Contains(pointer))) Reload(true);
            else if (escape || (click && Action(1).Contains(pointer))) Reload(false);
        }
    }

    static Rect Home(int i) => new Rect(480,329+i*70,320,56);
    static Rect Action(int i) => new Rect(450,355+i*65,380,52);
    void Fill(Rect r, Color c)
    {
        GUI.color=c; GUI.DrawTexture(r,Texture2D.whiteTexture); GUI.color=Color.white;
    }
    void Label(Rect r,string value,int size,Color color,TextAnchor anchor=TextAnchor.MiddleLeft,bool bold=false)
    {
        text.fontSize=size; text.normal.textColor=color; text.alignment=anchor;
        text.fontStyle=bold ? FontStyle.Bold : FontStyle.Normal;
        GUI.Label(r,value,text);
    }
    void Button(Rect r,string caption,string key,bool primary=false)
    {
        bool hot=r.Contains(pointer);
        Fill(r,primary ? (hot ? Color.white : mint) : (hot ? new Color32(49,78,104,255) : slab));
        Label(new Rect(r.x+19,r.y,r.width-38,r.height),caption,21,primary ? ink : Color.white,TextAnchor.MiddleLeft,true);
        Label(new Rect(r.x+19,r.y,r.width-38,r.height),key,14,primary ? ink : soft,TextAnchor.MiddleRight,true);
    }
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || reloading) return;
        if (text == null) text = new GUIStyle { richText=false, clipping=TextClipping.Overflow };
        LayoutScreen();
        Matrix4x4 matrix=GUI.matrix;
        if (mode == Mode.Home) Fill(new Rect(0,0,Screen.width,Screen.height),ink);
        if (mode == Mode.Pause || mode == Mode.Finish)
            Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.01f,.04f,.10f,.72f));
        GUI.matrix=Matrix4x4.TRS(new Vector3(left,top,0),Quaternion.identity,new Vector3(scale,scale,1));
        if (mode == Mode.Home) {
            Label(new Rect(0,177,1280,104),"SkyRun",76,Color.white,TextAnchor.MiddleCenter,true);
            if (best > 0) Label(new Rect(0,271,1280,30),"Рекорд   "+FormatTime(best),18,soft,TextAnchor.MiddleCenter);
            for (int i=0;i<2;i++)
            {
                Rect r=Home(i);
                bool hot=r.Contains(pointer);
                Fill(r,i==0 ? (hot ? Color.white : mint) : (hot ? new Color32(50,74,94,255) : slab));
                Label(r,i==0 ? "Играть" : "Выход",22,i==0 ? ink : Color.white,TextAnchor.MiddleCenter,true);
            }
            Label(new Rect(0,641,1280,36),"WASD   Движение       Shift   Бег       Пробел ×2   Двойной прыжок       E   Дэш       Esc   Пауза       R   Заново",16,soft,TextAnchor.MiddleCenter);
        } else if (mode == Mode.Running) {
            Fill(new Rect(522,20,236,62),new Color(.02f,.06f,.12f,.88f));
            Fill(new Rect(522,20,5,62),mint);
            Label(new Rect(522,20,236,62),clock,33,Color.white,TextAnchor.MiddleCenter,true);
            float feet=runner.FootHeight;
            if(feet<RoutePlatform.PlatformLimit+12f)
            {
                float remaining=Mathf.Max(0f,feet-RoutePlatform.PlatformLimit);
                Color tint=Color.Lerp(coral,new Color32(255,183,32,255),remaining/12f);
                var bar=new Rect(452,548,376,44);
                Fill(bar,ink);
                Fill(new Rect(bar.x,bar.yMax-4,bar.width*Mathf.Clamp01(remaining/12f),4),tint);
                Label(bar,"До лавы    "+Mathf.Max(0,Mathf.CeilToInt(remaining))+" м",18,tint,TextAnchor.MiddleCenter,true);
            }
            Fill(new Rect(637,357,6,6),ink);
            Fill(new Rect(638,358,4,4),Color.white);
            Label(new Rect(24,658,370,45),"ESC / ПКМ   Пауза      R   Заново",16,Color.white,TextAnchor.MiddleLeft,true);
        } else {
            bool paused=mode==Mode.Pause;
            Fill(new Rect(404,106,472,paused?487:425),ink);
            Fill(new Rect(404,106,472,5),paused?mint:coral);
            Label(new Rect(450,139,380,30),paused?"SKYRUN    /    "+clock:"SKYRUN    /    212,5 М",16,mint,TextAnchor.MiddleLeft,true);
            Label(new Rect(448,172,390,58),paused?"Пауза":"Трасса пройдена!",38,Color.white,TextAnchor.MiddleLeft,true);
            if (paused) {
                Label(new Rect(450,244,380,39),"Чувствительность мыши",19,soft);
                Label(new Rect(450,244,380,39),Sensitivity.ToString("0.00")+"×",20,mint,TextAnchor.MiddleRight,true);
                float width=380*Mathf.InverseLerp(.1f,3f,Sensitivity);
                Fill(new Rect(450,302,380,6),slab); Fill(new Rect(450,302,width,6),mint);
                Fill(new Rect(442+width,294,16,22),Color.white);
                Button(Action(0),"Продолжить","ESC / ПКМ",true);
                Button(Action(1),"Заново","R");
                Button(Action(2),"Главное меню","");
            } else {
                Label(new Rect(450,234,380,61),FormatTime(final),48,coral,TextAnchor.MiddleLeft,true);
                Label(new Rect(450,296,380,34),"Личный рекорд    "+FormatTime(best),18,soft);
                Button(Action(0),"Ещё раз","R",true);
                Button(Action(1),"Главное меню","ESC");
            }
        }
        GUI.matrix=matrix;
    }
}


