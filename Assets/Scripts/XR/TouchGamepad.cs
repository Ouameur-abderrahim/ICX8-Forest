using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ICX8.Forest
{
    /// <summary>
    /// On-screen gamepad for tablets: floating move stick (left), camera stick (bottom-right), look pad
    /// (drag on the right half), Run (hold), Jump and Recenter buttons. Built at runtime, no prefab or scene setup needed.
    /// Read by <see cref="ForestDesktopPlayer"/>; hidden automatically when an XR headset is active.
    /// </summary>
    public sealed class TouchGamepad : MonoBehaviour
    {
        public Vector2 Move => move.Value;
        public bool Run => runButton != null && runButton.Held;
        bool jumpPressed;
        /// <summary>True once per press of the Jump button.</summary>
        public bool ConsumeJump() { bool j = jumpPressed; jumpPressed = false; return j; }
        public System.Action Recentered;

        /// <summary>One virtual stick: floating (appears under the thumb) or fixed in place.</summary>
        sealed class Stick
        {
            public TouchZone zone; public RectTransform knobBase, knob;
            public Vector2 rest; public float radius; public bool floating;
            public Vector2 Value;
        }
        ExperienceSettings settings;
        Vector2 look;
        Stick move, cam;
        TouchZone lookZone, runButton, recenterButton, jumpButton;
        RectTransform lookHint;
        static Sprite disc, ring;

        /// <summary>Look delta (degrees, x = yaw, y = pitch) accumulated since the last call.</summary>
        public Vector2 ConsumeLook() { var l = look; look = Vector2.zero; return l; }

        public static bool ShouldShow(ExperienceSettings s)
        {
            if (s == null || s.touchControls == TouchControlsMode.Never) return false;
            if (s.touchControls == TouchControlsMode.Always) return true;
            return Application.isMobilePlatform || UnityEngine.InputSystem.Touchscreen.current != null;
        }

        public static TouchGamepad Create(ExperienceSettings s)
        {
            var go = new GameObject("Touch Gamepad");
            var pad = go.AddComponent<TouchGamepad>();
            pad.Build(s);
            return pad;
        }

        void Build(ExperienceSettings s)
        {
            settings = s;
            if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>();
            }
            if (disc == null) disc = MakeSprite(false);
            if (ring == null) ring = MakeSprite(true);

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080)/Mathf.Max(.3f,s.touchControlsScale);
            scaler.matchWidthOrHeight = .5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)transform;
            float a = s.touchControlsOpacity;

            // Look pad: whole right half (sticks and buttons are drawn above it and take their own touches).
            lookZone = Zone(root,"Look pad",TouchZone.Kind.Look,new Vector2(.42f,0),new Vector2(1,1));
            lookHint = Label(root,"Glisser pour regarder",new Vector2(.71f,.55f),30,a*.8f);

            // Left: floating move stick (appears where the thumb touches, rests bottom-left).
            var moveZone = Zone(root,"Move zone",TouchZone.Kind.Stick,new Vector2(0,0),new Vector2(.42f,.7f));
            move = MakeStick(moveZone,"Avancer",new Vector2(250,250),true,new Color(1,1,1,a));

            // Right: fixed camera stick in the bottom-right corner (same look as the move stick).
            var camZone = Zone(root,"Camera zone",TouchZone.Kind.Stick,new Vector2(1,0),new Vector2(1,0));
            var cz = (RectTransform)camZone.transform;
            cz.pivot = new Vector2(1,0); cz.sizeDelta = new Vector2(500,520); cz.anchoredPosition = Vector2.zero;
            cam = MakeStick(camZone,"Caméra",new Vector2(250,260),false,new Color(.75f,.85f,1f,a));

            // Buttons on the other side of the camera stick.
            runButton = Button(root,"Courir",new Vector2(-610,170),180,new Color(.45f,.85f,.5f,a));
            recenterButton = Button(root,"Recentrer",new Vector2(-600,380),125,new Color(.55f,.75f,1f,a));
            jumpButton = Button(root,"Sauter",new Vector2(-830,150),150,new Color(1f,.8f,.4f,a));
        }

        Stick MakeStick(TouchZone zone, string label, Vector2 rest, bool floating, Color color)
        {
            var st = new Stick { zone = zone, rest = rest, radius = 130, floating = floating };
            st.knobBase = Circle((RectTransform)zone.transform,label+" stick",ring,st.radius*2,color);
            st.knobBase.anchorMin = st.knobBase.anchorMax = Vector2.zero; st.knobBase.anchoredPosition = rest;
            st.knob = Circle(st.knobBase,label+" knob",disc,110,color);
            var text = Label(st.knobBase,label,new Vector2(.5f,.5f),26,color.a);
            text.anchoredPosition = new Vector2(0,-st.radius-28);
            return st;
        }

        void Update()
        {
            bool xr = UnityEngine.XR.XRSettings.isDeviceActive;
            if (GetComponent<Canvas>().enabled == xr) GetComponent<Canvas>().enabled = !xr;
            Feedback(runButton); Feedback(recenterButton); Feedback(jumpButton);
            // Camera stick turns continuously, like a gamepad right stick.
            if (cam != null && cam.Value != Vector2.zero)
                look += cam.Value*settings.gamepadLookSpeed*Time.unscaledDeltaTime;
        }
        static void Feedback(TouchZone b)
        {
            if (b == null) return;
            b.transform.localScale = Vector3.one*(b.Held ? .92f : 1f);
        }

        /// <summary>Simulates both sticks, a look drag and a Run press (automated test). Returns true when all respond.</summary>
        public bool SelfTest(out string report)
        {
            var es = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            Canvas.ForceUpdateCanvases();
            bool Push(Stick st, int id, out bool released)
            {
                Vector2 center = RectTransformUtility.WorldToScreenPoint(null,st.knobBase.position);
                var finger = new PointerEventData(es) { pointerId = id, position = center };
                st.zone.OnPointerDown(finger);
                finger.position = center+Vector2.up*st.radius*GetComponent<Canvas>().scaleFactor; st.zone.OnDrag(finger); // full deflection
                bool pushed = st.Value.y > .5f;
                if (!pushed) Debug.Log($"[Forest/Touch] stick test value {st.Value} screen {Screen.width}x{Screen.height} scale {GetComponent<Canvas>().scaleFactor}");
                st.zone.OnPointerUp(finger);
                released = st.Value == Vector2.zero;
                return pushed;
            }
            bool moved = Push(move,7,out bool released);
            bool camMoved = Push(cam,10,out bool camReleased);
            var drag = new PointerEventData(es) { pointerId = 8, delta = new Vector2(100,0) };
            lookZone.OnPointerDown(drag); lookZone.OnDrag(drag); lookZone.OnPointerUp(drag);
            bool looked = ConsumeLook().x > 1;
            var press = new PointerEventData(es) { pointerId = 9 };
            runButton.OnPointerDown(press); bool running = Run; runButton.OnPointerUp(press);
            bool runReleased = !Run;
            jumpButton.OnPointerDown(press); jumpButton.OnPointerUp(press); bool jumped = ConsumeJump() && !ConsumeJump();
            report = $"stick {moved}, release {released}, camera stick {camMoved && camReleased}, look {looked}, run {running && runReleased}, jump {jumped}";
            return moved && released && camMoved && camReleased && looked && running && runReleased && jumped;
        }

        // ---- zone callbacks ---------------------------------------------------------------
        Stick StickOf(TouchZone z) => move != null && z == move.zone ? move : cam != null && z == cam.zone ? cam : null;
        public void ZoneDown(TouchZone z, PointerEventData e)
        {
            var st = StickOf(z);
            if (st != null)
            {
                if (st.floating) { st.knobBase.anchoredPosition = Local(z,e.position); st.knob.anchoredPosition = Vector2.zero; }
                else ZoneDrag(z,e); // fixed stick reacts immediately
            }
            else if (z == recenterButton) Recentered?.Invoke();
            else if (z == jumpButton) jumpPressed = true;
            if ((z == lookZone || (cam != null && z == cam.zone)) && lookHint != null) { Destroy(lookHint.gameObject); lookHint = null; }
        }
        public void ZoneDrag(TouchZone z, PointerEventData e)
        {
            var st = StickOf(z);
            if (st != null)
            {
                var offset = Vector2.ClampMagnitude(Local(z,e.position)-st.knobBase.anchoredPosition,st.radius);
                st.knob.anchoredPosition = offset;
                var v = offset/st.radius;
                st.Value = v.magnitude < .12f ? Vector2.zero : v*Mathf.InverseLerp(.12f,1,v.magnitude)/v.magnitude;
            }
            else if (z == lookZone)
                look += e.delta*(1080f/Mathf.Max(1,Screen.height))*settings.touchLookSensitivity;
        }
        public void ZoneUp(TouchZone z)
        {
            var st = StickOf(z);
            if (st == null) return;
            st.Value = Vector2.zero;
            st.knobBase.anchoredPosition = st.rest; st.knob.anchoredPosition = Vector2.zero;
        }

        // ---- UI construction helpers ------------------------------------------------------
        Vector2 Local(TouchZone z, Vector2 screen)
        {
            var rect = (RectTransform)z.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,screen,null,out var p);
            return p-rect.rect.min; // relative to the zone's bottom-left corner
        }
        TouchZone Zone(RectTransform parent, string name, TouchZone.Kind kind, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(Image));
            var r = (RectTransform)go.transform; r.SetParent(parent,false);
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = new Color(0,0,0,0); // invisible but catches touches
            var z = go.AddComponent<TouchZone>(); z.kind = kind; z.owner = this;
            return z;
        }
        TouchZone Button(RectTransform parent, string text, Vector2 fromBottomRight, float size, Color color)
        {
            var r = Circle(parent,text,disc,size,color);
            r.anchorMin = r.anchorMax = new Vector2(1,0); r.anchoredPosition = fromBottomRight;
            r.GetComponent<Image>().raycastTarget = true;
            var l = Label(r,text,new Vector2(.5f,.5f),size > 150 ? 34 : 26,1);
            l.GetComponent<Text>().color = new Color(.08f,.1f,.08f,.9f);
            var z = r.gameObject.AddComponent<TouchZone>(); z.kind = TouchZone.Kind.Button; z.owner = this;
            return z;
        }
        static RectTransform Circle(RectTransform parent, string name, Sprite sprite, float size, Color color)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(Image));
            var r = (RectTransform)go.transform; r.SetParent(parent,false);
            r.sizeDelta = new Vector2(size,size);
            var img = go.GetComponent<Image>(); img.sprite = sprite; img.color = color; img.raycastTarget = false;
            return r;
        }
        static RectTransform Label(RectTransform parent, string text, Vector2 anchor, int size, float alpha)
        {
            var go = new GameObject(text+" label",typeof(RectTransform),typeof(Text));
            var r = (RectTransform)go.transform; r.SetParent(parent,false);
            r.anchorMin = r.anchorMax = anchor; r.sizeDelta = new Vector2(420,60);
            var t = go.GetComponent<Text>();
            t.text = text; t.fontSize = size; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.color = new Color(1,1,1,alpha);
            go.AddComponent<Shadow>().effectColor = new Color(0,0,0,.6f*alpha);
            return r;
        }
        static Sprite MakeSprite(bool hollow)
        {
            const int n = 128; var tex = new Texture2D(n,n,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n*n]; float c = (n-1)*.5f;
            for (int y=0;y<n;y++) for (int x=0;x<n;x++)
            {
                float d = Mathf.Sqrt((x-c)*(x-c)+(y-c)*(y-c));
                float outer = Mathf.Clamp01(c-d), alpha = outer;
                if (hollow) alpha = outer*Mathf.Clamp01(d-(c-9)) + outer*.18f; // ring + faint fill
                px[y*n+x] = new Color32(255,255,255,(byte)(Mathf.Clamp01(alpha)*255));
            }
            tex.SetPixels32(px); tex.Apply();
            return Sprite.Create(tex,new Rect(0,0,n,n),new Vector2(.5f,.5f),100);
        }
    }
}
