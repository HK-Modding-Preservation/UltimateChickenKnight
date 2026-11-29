using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Architect.Editor;
using Architect.Objects;
using Architect.Objects.Categories;
using Architect.Objects.Groups;
using Architect.Objects.Placeable;
using Architect.Placements;
using Architect.Sharer;
using Architect.Storage;
using Architect.Utils;
using UltimateChickenKnight.Mp;
using UltimateChickenKnight.Mp.Data;
using UltimateChickenKnight.Picker;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;
using static System.String;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace UltimateChickenKnight;

public static class UcsEditorUI
{
    private static readonly Sprite BoxSprite = ResourceUtils.LoadSpriteResource("box", FilterMode.Point);
    private static readonly Sprite WinBoxSprite = ResourceUtils.LoadSpriteResource("win_box", FilterMode.Point);
    
    #region Pool
    private static readonly Pool Pool = new(
        new EraserElement(),
        new CategoryElement(Categories.Enemies, 200),
        new CategoryElement(Categories.Abilities, 20, s =>
        {
            return s switch
            {
                    "Mask Shard" or 
                    "Vessel Fragment" => false,
                _ => true
            };
        }),
        new CategoryElement(Categories.Hazards, 800),
        new CategoryElement(Categories.Misc, 140, s =>
        {
            if (s.Contains("Statue") || s.Contains("Breakable") || s.Contains("Lantern")) return true;
            return s switch
            {
                "Grub Bottle"
                    or "Infected Blob S"
                    or "Infected Blob L"
                    or "Infected Vine"
                    or "Lifeblood Cocoon"
                    or "Millibelle"
                    or "Crystal Barrel"
                    or "Infected Drip" => true,
                _ => false
            };
        }),
        new CategoryElement(Categories.Solids, 160),
        new CategoryElement(Categories.Interactable, 25, s => 
            s.Contains("Breakable") || 
            s.Contains("Dive") || 
            s.Contains("Soul") || 
            s.Contains("Retainer") || 
            s == "Shade Gate"),
        new CategoryElement(Categories.Platforming, 500, s =>
        {
            return s switch
            {
                "Colosseum Wall" or "Colosseum Platform" or "Water Area" => false,
                _ => true
            };
        })
    );
    #endregion
    
    public static int Seed;
    public static int PlayerCount;
    
    private static GameObject _ui;
    private static GameObject _selector;
    private static GameObject _playerInfo;
    private static readonly List<PlayerInfo> InfoLines = [];

    private static NamePreview _namePreview;
    
    public static float CursorRot;
    public static bool CursorFlipped;

    private static readonly List<ImageSelector> Images = [];

    public static void Init()
    {
        _ui = new GameObject("[UCS] UI");
        Object.DontDestroyOnLoad(_ui);

        _ui.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = _ui.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        _ui.AddComponent<GraphicRaycaster>();

        var img = UIUtils.MakeImage("Selector", _ui, Vector2.zero,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(200, 200));

        img.preserveAspect = true;
        img.sprite = BoxSprite;
        _selector = img.gameObject;
        _selector.RemoveOffset();
        _selector.SetActive(false);
        
        ((RectTransform)_selector.transform).sizeDelta = new Vector2(800, 200);

        var i = 0;
        for (var x = -2; x <= 2; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                var select = UIUtils.MakeImage($"Object {i}", _selector,
                    Vector2.zero,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(250, 250));
                select.preserveAspect = true;

                var selector = select.gameObject.AddComponent<ImageSelector>();
                selector.img = select;
                selector.index = i;
                selector.generalPos = new Vector2(x * 250, y * 250);
                Images.Add(selector);
                
                i++;
            }
        }
        
        typeof(EditManager).Hook(nameof(EditManager.ShouldShowCursor),
            (Func<bool> orig) => orig() || UcsEditManager.IsEditing && _currentObject == null);
        
        var userInfo = UIUtils.MakeImage("User Info", _ui, Vector2.zero,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(200, 200));
        
        userInfo.preserveAspect = true;
        userInfo.sprite = WinBoxSprite;
        _playerInfo = userInfo.gameObject;
        _playerInfo.RemoveOffset();
        _playerInfo.SetActive(false);

        for (var y = 0; y < 5; y++)
        {
            for (var x = 0; x <= 1; x++)
            {
                var userLine = new GameObject($"User {y}");
                userLine.transform.SetParent(_playerInfo.transform);
                userLine.RemoveOffset();

                var xPos = -360 + x * 410;
                var yPos = (2 - y) * 85;

                var pi = userLine.AddComponent<PlayerInfo>();

                var bg = UIUtils.MakeImage("Score Bg", userLine,
                    new Vector2(xPos + 192, yPos),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(650, 100));
                bg.sprite = UIUtils.Square;
                bg.color = new Color(0.588f, 0.294f, 0, 0.2f);

                pi.score = UIUtils.MakeImage("Score", userLine,
                    new Vector2(xPos + 30, yPos),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0, 80));
                pi.score.sprite = UIUtils.Square;
                pi.score.rectTransform.pivot = new Vector2(0, 0.5f);

                pi.img = UIUtils.MakeImage("Profile", userLine,
                    new Vector2(xPos, yPos),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(120, 120));
                pi.img.preserveAspect = true;

                pi.userText = UIUtils.MakeLabel("Name", userLine,
                        new Vector2(xPos, yPos - 5),
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f))
                    .textComponent;
                pi.userText.color = Color.black;
                pi.userText.fontSize = 12;
                pi.userText.alignment = TextAnchor.LowerCenter;

                pi.scoreText = UIUtils.MakeLabel("ScoreText", userLine,
                        new Vector2(xPos + 80, yPos),
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f))
                    .textComponent;
                pi.scoreText.color = Color.black;
                pi.scoreText.fontSize = 12;
                pi.scoreText.alignment = TextAnchor.MiddleLeft;
                pi.scoreText.transform.SetAsLastSibling();

                pi.newsText = UIUtils.MakeLabel("NewsText", userLine,
                        new Vector2(xPos + 300, yPos),
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f))
                    .textComponent;
                pi.newsText.color = Color.black;
                pi.newsText.fontSize = 12;
                pi.newsText.alignment = TextAnchor.MiddleRight;
                pi.newsText.transform.SetAsLastSibling();

                InfoLines.Add(pi);
            }
        }

        ((RectTransform)_playerInfo.transform).sizeDelta = new Vector2(800, 600);

        var np = UIUtils.MakeImage("Name Preview", _ui, Vector2.zero,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(10, 10));
        np.raycastTarget = false;

        np.color = Color.black;
        np.sprite = UIUtils.Square;
        
        _namePreview = np.gameObject.AddComponent<NamePreview>();
        _namePreview.img = np;
        _namePreview.text = UIUtils.MakeLabel("Text", _namePreview.gameObject,
            Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)).textComponent;
        _namePreview.text.fontSize = 24;
        _namePreview.text.raycastTarget = false;
        _namePreview.text.alignment = TextAnchor.MiddleCenter;
        
        _namePreview.gameObject.SetActive(false);
    }

    public class NamePreview : MonoBehaviour
    {
        public Image img;
        public Text text;
        public string currentText;
        private Vector3 _offset;

        private void Update()
        {
            transform.position = Input.mousePosition + _offset;
        }

        public void UpdateText(string txt)
        {
            currentText = txt;
            text.text = txt;
            img.rectTransform.sizeDelta = new Vector2(text.preferredWidth + 5, text.preferredHeight + 5);
            _offset = img.rectTransform.sizeDelta;
            Update();
        }
    }

    public class PlayerInfo : MonoBehaviour
    {
        public Image img;
        public Image score;
        public Text userText;
        public Text scoreText;
        public Text newsText;
    }

    public class ImageSelector : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        // Will be around here with some variation
        public Vector2 generalPos;
        // Will be here
        public Vector2 targetPos;
        // Time spent flying to target
        public float time;
        
        public Image img;
        public int index;
        public SelectableObject Target;

        private bool _in;

        public RectTransform RectTransform
        {
            get
            {
                if (field) return field;
                return field = transform as RectTransform;
            }
        }
        
        public void OnPointerClick(PointerEventData eventData)
        {
            if (time < 3) return;

            if (_currentObject != null) return;
            _currentObject = Target;
            gameObject.SetActive(false);
            
            UcsClientAddon.Send(index);
        }

        private void OnDisable()
        {
            _in = false;
            OnPointerExit(null);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (time < 3)
            {
                _in = true;
                return;
            }

            _in = false;

            _namePreview.UpdateText(Target.GetName());
            _namePreview.gameObject.SetActive(true);
        }
        
        public void OnPointerExit(PointerEventData _)
        {
            _in = false;
            if (time < 3) return;
            
            if (_namePreview.currentText == Target.GetName()) _namePreview.gameObject.SetActive(false);
        }
        
        private void Update()
        {
            time += Time.deltaTime * 3;
            RectTransform.anchoredPosition = time switch
            {
                < 0.5f => new Vector2(-time * 14, 0),
                < 1.5f => new Vector2((time - 1) * 14, 0),
                < 2 => new Vector2((2 - time) * 14, 0),
                _ => Vector2.Lerp(Vector2.zero, targetPos, Mathf.Clamp01(time - 2))
            };
            
            if (_in && time >= 3) OnPointerEnter(null);
        }
    }

    public static void DoOpen()
    {
        UltimateChickenKnight.Instance.StartCoroutine(Open());
    }
    
    private static IEnumerator Open()
    {
        _currentObject = null;

        List<SelectableObject> selected = [];
        Random.InitState(Seed);
        var num = Math.Min(Math.Max(PlayerCount, 8) + Random.RandomRangeInt(1, 4), 15);
        HashSet<int> enable = [];
        while (enable.Count < num) enable.Add(Random.RandomRangeInt(0, 15));
        Seed++;
        
        for (var i = 0; i < 15; i++)
        {
            var selector = Images[i];

            if (!enable.Contains(i))
            {
                selector.gameObject.SetActive(false);
                continue;
            }

            selector.time = 0;
            selector.RectTransform.anchoredPosition = Vector2.zero;
            selector.targetPos = selector.generalPos + new Vector2(Random.Range(-35f, 35f), Random.Range(-35f, 35f));
                
            var img = selector.img;
            var selectable = Pool.Generate(Seed);

            while (selected.Contains(selectable) || Random.value > 0.8f)
            {
                Seed++;
                selectable = Pool.Generate(Seed);
            }
            selected.Add(selectable);
            selector.Target = selectable;

            if (selectable is PreloadObject { Loaded: false }) yield return selectable.EnsureLoaded();
            
            img.sprite = selectable.GetUISprite();

            var rot = 0f;
            
            img.transform.SetScaleX(0.5f);
            img.transform.SetScaleY(0.5f);

            if (selectable is PlaceableObject placeable)
            {
                switch (placeable.GetUISprite().packingRotation)
                {
                    case SpritePackingRotation.FlipHorizontal:
                        img.transform.SetScaleX(-0.5f);
                        break;
                    case SpritePackingRotation.FlipVertical:
                        img.transform.SetScaleY(-0.5f);
                        break;
                    case SpritePackingRotation.Rotate180:
                        rot += 180;
                        break;
                }

                rot += placeable.Rotation + placeable.ChildRotation + placeable.Tk2dRotation;
            }
            
            img.transform.SetRotationZ(rot);
            selector.gameObject.SetActive(true);
            
            Seed = Random.RandomRangeInt(0, int.MaxValue);
        }
        _selector.SetActive(true);
    }

    private static SelectableObject _currentObject;

    public static void Select(int index)
    {
        Images[index].gameObject.SetActive(false);
    }

    public static void Close()
    {
        _selector.SetActive(false);
        _namePreview.gameObject.SetActive(false);
    }

    public static void FinishSelect()
    {
        UltimateChickenKnight.Instance.StartCoroutine(DoFinishSelect());
    }

    private static IEnumerator DoFinishSelect()
    {
        yield return new WaitForSeconds(1);
        PlayerData.instance.disablePause = false;
        
        _selector.SetActive(false);
        _namePreview.gameObject.SetActive(false);
        CursorRot = 0;
        CursorFlipped = false;

        UcsCursorManager.ObjectChanged = true;
        RefreshCursor();
    }

    private static void RefreshCursor()
    {
        UcsCursorManager.Refresh(_currentObject);
    }

    private static ObjectPlacement _bluePlacement;
    
    public class UcsCursor : MonoBehaviour
    {
        public Vector3 offset;
        
        private void Update()
        {
            if (Settings.Rotate.IsPressed && _currentObject is PlaceableObject p)
            {
                var group = p.GetRotationGroup();
                
                float i;
                if (group == RotationGroup.All && Settings.Rotate.IsPressed) i = Time.deltaTime * 60;
                else if (Settings.Rotate.WasPressed)
                    i = group switch
                    {
                        RotationGroup.Vertical => 180,
                        RotationGroup.Three => 90,
                        RotationGroup.Four => 90,
                        RotationGroup.Eight => 45,
                        _ => 0
                    };
                else return;
                if (Input.GetKey(KeyCode.LeftShift)) i = -i;

                var rot = CursorRot + i;
                if (group == RotationGroup.Three && Mathf.Approximately(rot, 180)) rot = 270;

                CursorRot = rot;
                RefreshCursor();
            }

            if (Settings.Flip.WasPressed)
            {
                CursorFlipped = !CursorFlipped;
                RefreshCursor();
            }
            
            transform.position = EditManager.GetWorldPos(Input.mousePosition) + offset;
            if (!UcsEditManager.IsEditing) gameObject.SetActive(false);

            string id;
            if (_currentObject is PlaceableObject place) id = place.GetId();
            else id = "eraser";
            UcsClientAddon.SendCursorInfo(
                id,
                transform.GetRotation2D(),
                transform.position,
                transform.localScale);

            if (_currentObject is PlaceableObject placeable)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    var pos = EditManager.GetWorldPos(Input.mousePosition);
                    pos.z = placeable.ZPosition;

                    if (UcsObjects.SafeRanges.Any(o =>
                        {
                            return UcsCursorManager.Mrs.Any(m =>
                            {
                                if (!m) return false;
                                if (m.name.Contains("haze") || m.name.Contains("Light")) return false;
                                var closest = m.bounds.ClosestPoint(o.transform.position);
                                if (_currentObject.GetName() == "Falling Lava") closest.y = o.transform.GetPositionY();
                                return o && o.WithinRange(closest);
                            }) || UcsCursorManager.Srs.Any(m =>
                            {
                                if (!m) return false;
                                if (m.name.Contains("haze") || m.name.Contains("Light")) return false;
                                var closest = m.bounds.ClosestPoint(o.transform.position);
                                if (_currentObject.GetName() == "Falling Lava") closest.y = o.transform.GetPositionY();
                                return o && o.WithinRange(closest);
                            });
                        }))
                    {
                        StartCoroutine(BlinkRed());
                        return;
                    }

                    gameObject.SetActive(false);
                    var obj = new ObjectPlacement(
                        placeable,
                        pos,
                        $"{Guid.NewGuid().ToString()[..8]} [UCS]",
                        CursorFlipped,
                        CursorRot,
                        1,
                        false,
                        0,
                        [],
                        [],
                        placeable.ConfigGroup
                            .Select(cfg => cfg.GetDefaultValue())
                            .Where(dv => dv != null).ToArray()
                    );

                    UcsClientAddon.DoPlace(obj);
                }
            }
            else
            {
                var placement = UcsEditManager.CurrentEdits.Placements
                    .FirstOrDefault(placement => placement.Touching(Input.mousePosition));

                if (_bluePlacement != placement)
                {
                    _bluePlacement?.ClearHoverColour();
                    _bluePlacement = placement;
                    _bluePlacement?.SetHoverColour();
                }

                if (placement == null) return;

                if (Input.GetMouseButtonDown(0))
                {
                    gameObject.SetActive(false);
                    UcsClientAddon.DoErase(placement);
                }
            }
        }

        private static IEnumerator BlinkRed()
        {
            for (var i = 0f; i < 1f; i += 0.1f)
            {
                var c = Color.Lerp(Color.white, Color.red, i);
                UcsCursorManager.CursorPreview.Settings = new PreviewUtils.PreviewSettings(c.r, c.g, c.b, 1);
                yield return new WaitForSeconds(0.01f);
            }
            for (var i = 0f; i < 1f; i += 0.1f)
            {
                var c = Color.Lerp(Color.red, Color.white, i);
                UcsCursorManager.CursorPreview.Settings = new PreviewUtils.PreviewSettings(c.r, c.g, c.b, 1);
                yield return new WaitForSeconds(0.01f);
            }

            UcsCursorManager.CursorPreview.Settings = new PreviewUtils.PreviewSettings(1, 1, 1, 1);
        }
    }

    private static readonly Dictionary<ushort, UcsForeignCursor> ForeignCursors = [];

    private static void CreateForeignCursor(ushort id)
    {
        var cursor = new GameObject($"[Architect] Foreign Cursor ({id})");
        Object.DontDestroyOnLoad(cursor);

        var fc = cursor.AddComponent<UcsForeignCursor>();
        fc.renderer = cursor.AddComponent<SpriteRenderer>();
        fc.renderer.color = new Color(0.2f, 0.8f, 1.0f, 0.6f);
        ForeignCursors[id] = fc;
    }

    public static IEnumerator UpdateForeignCursor(CursorInfoPacket data)
    {
        if (!ForeignCursors.ContainsKey(data.Id)) CreateForeignCursor(data.Id);

        var got = PlaceableObject.RegisteredObjects.TryGetValue(data.ObjectID, out var obj);
        if (got) yield return obj.EnsureLoaded();

        var cursor = ForeignCursors[data.Id];
        cursor.gameObject.SetActive(true);
        cursor.Setup(obj);
        cursor.UpdatePreview(data);
    }

    private class UcsForeignCursor : MonoBehaviour
    {
        public GameObject preview;
        public SpriteRenderer renderer;
        private PlaceableObject _obj;
        
        private void Update()
        {
            if (!UcsEditManager.IsEditing) gameObject.SetActive(false);
        }

        public void Setup(PlaceableObject obj)
        {
            if (obj == _obj && preview) return;
            _obj = obj;
            
            if (preview && preview != gameObject) Destroy(preview);
            
            if (obj != null)
            {
                renderer.sprite = null;

                var placement = obj.PreparePlacement(Vector3.zero, null, out _);
                var g = placement.PlaceGhost();
                g.transform.SetParent(transform);
                g.GetComponentInChildren<PreviewUtils.Preview>().Settings =
                    new PreviewUtils.PreviewSettings(0.2f, 0.8f, 1.0f, 0.6f);
                preview = g;
            }
            else
            {
                preview = gameObject;
                renderer.sprite = UcsEraser.Instance.GetUISprite();
            }
        }

        public void UpdatePreview(CursorInfoPacket data)
        {
            if (!preview) return;
            
            preview.transform.position = new Vector3(data.Pos.Item1, data.Pos.Item2, data.Pos.Item3);
            preview.transform.SetRotation2D(data.Rotation);
            preview.transform.localScale = new Vector3(data.Scale.Item1, data.Scale.Item2, data.Scale.Item3);
        }
    }

    public static void ShowInfo(List<(string, string, int, string)> userInfo)
    {
        userInfo.Sort((a, b) => 
            Compare(a.Item1, b.Item1, StringComparison.InvariantCulture));
        
        _playerInfo.SetActive(true);
        for (var i = 0; i < 10; i++)
        {
            if (i < userInfo.Count)
            {
                var info = userInfo[i];
                var line = InfoLines[i];
                
                line.gameObject.SetActive(true);
                line.userText.text = info.Item1;
                var tp = UcsConfig.CurrentSettings.targetPoints;
                line.scoreText.text = $"{info.Item3} / {tp}";
                line.newsText.text = info.Item4;
                line.score.rectTransform.sizeDelta 
                    = new Vector2(640f * info.Item3 / tp, 80);
                DoGetSprite(info.Item2, line.img, line.score);
            } else InfoLines[i].gameObject.SetActive(false);
        }
    }
    
    private static readonly Dictionary<string, Sprite> Cache = [];
    
    public class SpriteURL : MonoBehaviour;

    private static void DoGetSprite(string url, Image apply, Image colour)
    {
        var spriteURL = apply.gameObject.GetOrAddComponent<SpriteURL>();
        spriteURL.StopAllCoroutines();
        spriteURL.StartCoroutine(GetSprite(url, apply, colour));
    }
    
    private static IEnumerator GetSprite(string url, Image apply, Image colour)
    {
        if (Cache.TryGetValue(url, out var sprite))
        {
            apply.sprite = sprite;
            var tex = apply.sprite.texture;
            colour.color = tex.GetPixels(tex.mipmapCount - 1)[0];
            yield break;
        }
        apply.sprite = SharerManager.Placeholder;
        var www = UnityWebRequestTexture.GetTexture(url);
        www.timeout = 30;
        yield return www.SendWebRequest();

        if (www.result == UnityWebRequest.Result.Success)
        {
            var tex = DownloadHandlerTexture.GetContent(www);
            if (tex.width < 1 || tex.height < 1) apply.sprite = SharerManager.Placeholder;
            else
            {
                apply.sprite = Cache[url] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), default);
                colour.color = tex.GetPixels(tex.mipmapCount - 1)[0];
            }
        }
        else apply.sprite = SharerManager.Placeholder;
    }

    public static void HideInfo() => _playerInfo.SetActive(false);
    
    public static void HideSelect()
    {
        _selector.SetActive(false);
        _namePreview.gameObject.SetActive(false);
    }

    public static void HideForeignCursor(ushort id)
    {
        if (ForeignCursors.TryGetValue(id, out var cursor)) cursor.gameObject.SetActive(false);
    }

    public static void HideForeignCursors()
    {
        foreach (var cursor in ForeignCursors.Values) cursor.gameObject.SetActive(false);
    }
}