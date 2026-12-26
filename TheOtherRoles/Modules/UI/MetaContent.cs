using UnityEngine.Events;

#nullable enable

namespace TheOtherRoles.Modules.UI;

public class MetaContent
{
    public virtual Vector2 GetSize() => Vector2.zero;

    public virtual void Generate(GameObject obj) { }

    public Action<GameObject>? PostBuilder;
}

public class MSMargin(float width) : MetaContent
{
    public override Vector2 GetSize() => new(width, 0f);
}

public class MSString : MetaContent
{
    protected float width;
    protected string rawText;
    protected TextAlignmentOptions alignment;
    protected FontStyles style;
    protected float fontSize = 3f;
    protected float fontSizeMin = 2f;
    private readonly bool dontAllowWrapping;
    private readonly bool omitMargin;

    public TextMeshPro? text;

    /// <summary>行高；默认 0.5f。紧凑列表可调小以提高一屏条目数。</summary>
    public float RowHeight = 0.5f;

    public override Vector2 GetSize() => new(width + (omitMargin ? 0f : 0.06f), RowHeight);

    public MSString(float width, string text, TextAlignmentOptions alignment, FontStyles style)
    {
        this.width = width;
        rawText = text;
        this.alignment = alignment;
        this.style = style;
    }

    public MSString(float width, string text, float fontSize, float fontSizeMin,
        TextAlignmentOptions alignment, FontStyles style, bool dontAllowWrapping = false, bool omitMargin = false)
        : this(width, text, alignment, style)
    {
        this.fontSize = fontSize;
        this.fontSizeMin = fontSizeMin;
        this.dontAllowWrapping = dontAllowWrapping;
        this.omitMargin = omitMargin;
    }

    public MSString EditFontSize(float max, float min)
    {
        fontSize = max;
        fontSizeMin = min;
        return this;
    }

    public override void Generate(GameObject obj)
    {
        text = UObject.Instantiate(MetaScreen.TextPrefab);
        text.transform.SetParent(obj.transform);
        text.transform.localScale = Vector3.one;
        text.transform.localPosition = new Vector3(0f, 0f, -1f);

        text.alignment = alignment;
        text.fontStyle = style;
        text.rectTransform.sizeDelta = new Vector2(width - (omitMargin ? 0f : 0.2f), 0.36f);
        text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        text.text = rawText;
        text.color = Color.white;
        text.fontSize = text.fontSizeMax = fontSize;
        text.fontSizeMin = fontSizeMin;
        text.m_fontSizeBase = 3f;
        if (dontAllowWrapping) text.enableWordWrapping = false;
    }
}

public class MSTextArea : MetaContent
{
    protected Vector2 size;
    protected string rawText;
    protected TextAlignmentOptions alignment;
    protected FontStyles style;
    public TextMeshPro? text;
    public float fontSize;

    public override Vector2 GetSize() => new(size.x + 0.06f, size.y + 0.1f);

    public MSTextArea(Vector2 size, string text, float fontSize, TextAlignmentOptions alignment, FontStyles style)
    {
        this.size = size;
        rawText = text;
        this.fontSize = fontSize;
        this.alignment = alignment;
        this.style = style;
    }

    public override void Generate(GameObject obj)
    {
        text = UObject.Instantiate(MetaScreen.TextPrefab);
        text.transform.SetParent(obj.transform);
        text.transform.localScale = Vector3.one;
        text.transform.localPosition = new Vector3(0f, 0f, -1f);

        text.alignment = alignment;
        text.fontStyle = style;
        text.rectTransform.sizeDelta = size - new Vector2(0.2f, 0f);
        text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        text.text = rawText;
        text.color = Color.white;
        text.fontSize = text.fontSizeMax = fontSize;
        text.fontSizeMin = fontSize / 2;
        text.m_fontSizeBase = 3f;
    }
}

public class MSMultiString : MetaContent
{
    protected float width;
    protected string rawText;
    protected TextAlignmentOptions alignment;
    protected FontStyles style;
    public TextMeshPro? text;
    public float fontSize;

    public static int EstimateLines(float width, float fontSize, string text)
    {
        var usableWidth = Mathf.Max(0.5f, width - 0.21f);
        var charWidth = fontSize * 0.0385f;
        var perLine = Mathf.Max(1, Mathf.FloorToInt(usableWidth / charWidth));

        var lines = 0;
        foreach (var segment in text.Split('\n'))
        {
            var visualLength = 0;
            foreach (var c in segment)
                visualLength += c > 0x2000 ? 2 : 1;
            lines += Mathf.Max(1, (visualLength + perLine - 1) / perLine);
        }

        return Mathf.Max(1, lines);
    }

    public static float EstimateMultiHeight(float width, float fontSize, string text) =>
        0.1f + 0.145f * fontSize * EstimateLines(width, fontSize, text);

    public static List<string> WrapText(float width, float fontSize, string text)
    {
        var usableWidth = Mathf.Max(0.5f, width - 0.21f);
        var charWidth = fontSize * 0.0385f;
        var perLine = Mathf.Max(1, Mathf.FloorToInt(usableWidth / charWidth));

        var result = new List<string>();
        foreach (var segment in text.Split('\n'))
        {
            var line = new System.Text.StringBuilder();
            var visual = 0;

            void Flush()
            {
                result.Add(line.ToString());
                line.Clear();
                visual = 0;
            }

            var i = 0;
            while (i < segment.Length)
            {
                var c = segment[i];
                var isCjk = c > 0x2000;

                if (!isCjk && c != ' ')
                {
                    var wordEnd = i;
                    while (wordEnd < segment.Length && segment[wordEnd] <= 0x2000 && segment[wordEnd] != ' ')
                        wordEnd++;
                    var word = segment.Substring(i, wordEnd - i);
                    var wordVisual = word.Sum(ch => ch > 0x2000 ? 2 : 1);

                    if (visual > 0 && visual + wordVisual > perLine) Flush();
                    line.Append(word);
                    visual += wordVisual;
                    i = wordEnd;
                    continue;
                }

                var cost = isCjk ? 2 : 1;
                if (visual + cost > perLine) Flush();
                line.Append(c);
                visual += cost;
                i++;
            }

            Flush();
        }

        return result;
    }

    public override Vector2 GetSize() =>
        new(width + 0.06f, EstimateMultiHeight(width, fontSize, rawText));

    public MSMultiString(float width, float size, string text, TextAlignmentOptions alignment, FontStyles style)
    {
        this.width = width;
        fontSize = size;
        rawText = text;
        this.alignment = alignment;
        this.style = style;
    }

    public override void Generate(GameObject obj)
    {
        text = UObject.Instantiate(MetaScreen.TextPrefab);
        text.transform.SetParent(obj.transform);
        text.transform.localScale = Vector3.one;
        text.transform.localPosition = new Vector3(0f, 0f, -1f);

        text.alignment = alignment;
        text.fontStyle = style;
        text.rectTransform.sizeDelta = GetSize() - new Vector2(0.206f, 0.1f);
        text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        text.text = rawText;
        text.color = Color.white;
        text.fontSize = text.fontSizeMax = text.fontSizeMin = fontSize;
        text.m_fontSizeBase = 3f;
    }
}

public class MSSprite(ResourceSprite sprite, float margin, float scale) : MetaContent
{
    public SpriteRenderer? renderer;

    public override Vector2 GetSize() => (Vector2)sprite.GetSprite().bounds.size * scale + new Vector2(margin, margin);

    public override void Generate(GameObject obj)
    {
        renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite.GetSprite();
        renderer.transform.localScale = new Vector3(scale, scale, 1f);
    }
}

public class MSButton : MSString
{
    public Color? color;
    private readonly float height;
    private readonly Action onClick;
    public PassiveButton? button;

    public override Vector2 GetSize() => new(width + 0.1f, height + 0.12f);

    public MSButton(float width, float height, string text, FontStyles style, Action onClick, Color? color = null)
        : base(width, text, TextAlignmentOptions.Center, style)
    {
        this.color = color;
        this.height = height;
        this.onClick = onClick;
    }

    public override void Generate(GameObject obj)
    {
        button = MetaScreen.SetUpButton(obj, new Vector2(width, height), rawText, color);
        button.OnClick.AddListener((UnityAction)onClick);

        var label = button.transform.GetChild(0).GetComponent<TextMeshPro>();
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = style;
        text = label;
    }
}
