#nullable enable

namespace TheOtherRoles.Modules.UI.Help;

public class GameOptionsTab : HelpTab
{
    public override string TitleKey => "help.tab.options";
    public override int Priority => 30;

    public override bool UseScroll => true;

    private static CustomOptionType? filterType;

    private const float BaseFontSize = 1.15f;
    private const float HeaderScale = 1.2f;
    private const float RowHeight = 0.34f;
    private const float HeaderHeight = 0.4f;

    private readonly record struct Row(string Text, int Depth, bool IsHeader);

    public override void BuildHeader(MetaScreen.MSDesigner designer) => BuildFilterBar(designer);

    public override float HeaderAreaHeight => 0.54f;

    public override void Build(MetaScreen.MSDesigner designer)
    {
        foreach (var row in CollectRows())
        {
            var fontSize = BaseFontSize * (row.IsHeader ? HeaderScale : 1f);
            var height = row.IsHeader ? HeaderHeight : RowHeight;

            var indent = new string('\u3000', row.Depth * 2);
            var body = row.IsHeader ? row.Text : "- " + row.Text;

            designer.AddTopic(new MSString(designer.size.x - 0.2f, indent + body,
                fontSize, fontSize * 0.8f, TextAlignmentOptions.Left,
                row.IsHeader ? FontStyles.Bold : FontStyles.Normal)
            { RowHeight = height });
        }
    }

    private static void BuildFilterBar(MetaScreen.MSDesigner designer)
    {
        var types = new (CustomOptionType? type, string key)[]
        {
            (null, "help.options.filter.all"),
            (CustomOptionType.General, "help.options.filter.general"),
            (CustomOptionType.Impostor, "help.options.filter.impostor"),
            (CustomOptionType.Neutral, "help.options.filter.neutral"),
            (CustomOptionType.Crewmate, "help.options.filter.crewmate"),
            (CustomOptionType.Modifier, "help.options.filter.modifier"),
        };

        var contents = new List<MetaContent>();
        foreach (var (type, key) in types)
        {
            var captured = type;
            contents.Add(new MSButton(1.05f, 0.32f, key.Translate(), FontStyles.Normal,
                () => { filterType = captured; HelpScreen.Refresh(); },
                filterType == type ? Color.white : new Color(0.45f, 0.45f, 0.45f)));
        }

        designer.AddTopic(contents.ToArray());
        designer.CustomUse(0.1f);
    }

    private static IEnumerable<Row> CollectRows()
    {
        var options = CustomOption.Options
            .Where(o => filterType == null || o.Type == filterType)
            .Where(o => o.IsEnbaled())
            .ToArray();

        foreach (var typeGroup in options.GroupBy(o => o.Type))
        {
            yield return new Row("— " + TypeLabelOf(typeGroup.Key) + " —", 0, true);

            foreach (var option in typeGroup)
            {
                if (option.IsText)
                {
                    yield return new Row(option.GetName(), 0, true);
                    continue;
                }
                yield return new Row($"{option.GetName()}: {option.GetString()}", DepthOf(option), option.IsHeader);
            }
        }
    }

    private static int DepthOf(CustomOption option)
    {
        var depth = 0;
        var cur = option;
        while (cur.Parent != null && depth < 8)
        {
            depth++;
            cur = cur.Parent;
        }
        return depth;
    }

    private static string TypeLabelOf(CustomOptionType type) => type switch
    {
        CustomOptionType.General => "help.options.filter.general".Translate(),
        CustomOptionType.Impostor => "help.options.filter.impostor".Translate(),
        CustomOptionType.Neutral => "help.options.filter.neutral".Translate(),
        CustomOptionType.Crewmate => "help.options.filter.crewmate".Translate(),
        CustomOptionType.Modifier => "help.options.filter.modifier".Translate(),
        CustomOptionType.GhostRole => "help.roles.team.ghost".Translate(),
        _ => type.ToString()
    };
}
