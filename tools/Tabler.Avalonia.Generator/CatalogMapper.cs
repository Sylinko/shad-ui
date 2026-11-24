using System.Text;
using System.Text.RegularExpressions;

namespace Tabler.Avalonia.Generator;

/// <summary>
/// Builds and updates the immutable 1-to-1 Lucide-compatible Tabler catalog plus zero-byte shared-offset legacy aliases.
/// </summary>
internal static partial class CatalogMapper
{
    public const int AppendedStartId = 1702;

    // Prioritized explicit 1-to-1 semantic mappings from LucideIconKind names to Tabler slugs.
    // Everywhere-used unmapped slots appear first so they win any contested unclaimed Tabler slugs.
    private static readonly (string LucideName, string TablerSlug)[] ExplicitMappings =
    [
        ("Wrench", "tool"),
        ("Boxes", "packages"),
        ("ClipboardPaste", "clipboard-text"),
        ("CodeXml", "source-code"),
        ("Fullscreen", "arrows-maximize"),
        ("HardDrive", "server-2"),
        ("Import", "file-import"),
        ("ListChecks", "checklist"),
        ("ListFilter", "filter"),
        ("PaintbrushVertical", "paint"),
        ("RefreshCcw", "reload"),
        ("SquareArrowRightExit", "door-exit"),
        ("SquareArrowRightEnter", "door-enter"),
        ("SquareMenu", "menu-2"),
        ("TextSearch", "list-search"),
        ("WifiCog", "world-cog"),
        ("AppWindowMac", "browser"),
        ("BookText", "notes"),
        ("Cog", "settings-cog"),
        ("House", "home"),
        ("Bot", "robot"),
        ("Lightbulb", "bulb"),
        ("LightbulbOff", "bulb-off"),
        ("Languages", "language"),
        ("Save", "device-floppy"),
        ("Info", "info-circle"),
        ("Percent", "percentage"),
        ("PinOff", "pinned-off"),
        ("CheckCheck", "checks"),
        ("ChevronsUpDown", "selector"),
        ("ChevronsDownUp", "fold"),
        ("MousePointerClick", "click"),
        ("RefreshCw", "refresh"),
        ("RotateCcw", "rotate"),
        ("RotateCw", "rotate-clockwise"),
        ("IterationCw", "rotate-clockwise-2"),
        ("IterationCcw", "rotate-2"),
        ("Redo2", "arrow-forward-up"),
        ("Undo2", "arrow-back-up"),
        ("RedoDot", "arrow-forward"),
        ("UndoDot", "arrow-back"),
        ("ScanSearch", "zoom-scan"),
        ("ScanText", "text-scan-2"),
        ("SearchCode", "zoom-code"),
        ("SpellCheck", "text-spellcheck"),
        ("SquarePen", "edit"),
        ("Pen", "ballpen"),
        ("PenLine", "writing"),
        ("SquareTerminal", "terminal-2"),
        ("TextCursorInput", "forms"),
        ("TextInitial", "letter-case"),
        ("CaseLower", "letter-case-lower"),
        ("CaseUpper", "letter-case-upper"),
        ("CaseSensitive", "letter-case-toggle"),
        ("TextSelect", "select"),
        ("TextQuote", "blockquote"),
        ("TextAlignStart", "align-left"),
        ("TextAlignEnd", "align-right"),
        ("TextAlignCenter", "align-center"),
        ("TextAlignJustify", "align-left-justified"),
        ("ListIndentDecrease", "indent-decrease"),
        ("ListIndentIncrease", "indent-increase"),
        ("ListCollapse", "list-details"),
        ("ToolCase", "tools"),
        ("Type", "typography"),
        ("Layers", "stack-2"),
        ("Layers2", "stack"),
        ("Layers3", "stack-3"),
        ("Component", "components"),
        ("CircleQuestionMark", "help-circle"),
        ("Accessibility", "accessible"),
        ("AlarmClock", "alarm"),
        ("WifiSync", "wifi-2"),
        ("BookOpen", "book-2"),
        ("FileBraces", "file-code-2"),
        ("AudioLines", "wave-sine"),
        ("AudioWaveform", "waveform"),
        ("GitCompareArrows", "arrows-diff"),
        ("Group", "users-group"),
        ("Shapes", "category"),
        ("Kanban", "layout-kanban"),
        ("Funnel", "filter-2"),
        ("Maximize2", "arrows-diagonal"),
        ("Minimize2", "arrows-diagonal-minimize"),
        ("LocateFixed", "current-location"),
        ("LocateOff", "current-location-off"),
        ("ScrollText", "script"),
        ("SignpostBig", "direction-sign"),
        ("Sigma", "sum"),
        ("Pi", "math-pi"),
        ("LayoutPanelTop", "layout-navbar"),
        ("PanelLeft", "layout-sidebar"),
        ("PanelLeftClose", "layout-sidebar-left-collapse"),
        ("PanelLeftOpen", "layout-sidebar-left-expand"),
        ("PanelLeftDashed", "layout-sidebar-inactive"),
        ("PanelRight", "layout-sidebar-right"),
        ("PanelRightClose", "layout-sidebar-right-collapse"),
        ("PanelRightOpen", "layout-sidebar-right-expand"),
        ("PanelRightDashed", "layout-sidebar-right-inactive"),
        ("PanelTopClose", "layout-navbar-collapse"),
        ("PanelTopOpen", "layout-navbar-expand"),
        ("PanelTopDashed", "layout-navbar-inactive"),
        ("PanelBottom", "layout-bottombar"),
        ("PanelBottomClose", "layout-bottombar-collapse"),
        ("PanelBottomOpen", "layout-bottombar-expand"),
        ("PanelBottomDashed", "layout-bottombar-inactive"),
        ("AlignCenterHorizontal", "align-box-center-middle"),
        ("AlignStartVertical", "align-box-left-middle"),
        ("AlignEndVertical", "align-box-right-middle"),
        ("AlignStartHorizontal", "align-box-top-center"),
        ("AlignEndHorizontal", "align-box-bottom-center"),
        ("AlignHorizontalDistributeCenter", "layout-distribute-horizontal"),
        ("AlignVerticalDistributeCenter", "layout-distribute-vertical"),
        ("BetweenHorizontalStart", "row-insert-bottom"),
        ("BetweenHorizontalEnd", "row-insert-top"),
        ("BetweenVerticalStart", "column-insert-right"),
        ("BetweenVerticalEnd", "column-insert-left"),
        ("Grid2x2Plus", "layout-grid-add"),
        ("Grid2x2X", "layout-grid-remove"),
        ("Rows2", "layout-rows"),
        ("Columns2", "layout-columns"),
        ("GalleryHorizontal", "carousel-horizontal"),
        ("GalleryVertical", "carousel-vertical"),
        ("Play", "player-play"),
        ("Pause", "player-pause"),
        ("SkipBack", "player-skip-back"),
        ("SkipForward", "player-skip-forward"),
        ("ChevronFirst", "chevron-left-pipe"),
        ("ChevronLast", "chevron-right-pipe"),
        ("Monitor", "device-desktop"),
        ("Smartphone", "device-mobile"),
        ("Laptop", "device-laptop"),
        ("Tablet", "device-tablet"),
        ("Tv", "device-tv"),
        ("Cctv", "device-cctv"),
        ("Gamepad", "device-gamepad"),
        ("Gamepad2", "device-gamepad-2"),
        ("Projector", "device-projector"),
        ("Speaker", "device-speaker"),
        ("Watch", "device-watch"),
        ("CardSim", "device-sim"),
        ("CassetteTape", "device-audio-tape"),
        ("Hd", "badge-hd"),
        ("ClosedCaption", "badge-cc"),
        ("HeadphoneOff", "headphones-off"),
        ("Image", "photo"),
        ("Mic", "microphone"),
        ("MicOff", "microphone-off"),
        ("BatteryFull", "battery-4"),
        ("BatteryMedium", "battery-2"),
        ("BatteryLow", "battery-1"),
        ("BatteryWarning", "battery-exclamation"),
        ("CloudLightning", "cloud-bolt"),
        ("CloudRainWind", "cloud-storm"),
        ("DollarSign", "currency-dollar"),
        ("Euro", "currency-euro"),
        ("PoundSterling", "currency-pound"),
        ("JapaneseYen", "currency-yen"),
        ("IndianRupee", "currency-rupee"),
        ("RussianRuble", "currency-ruble"),
        ("SwissFranc", "currency-frank"),
        ("TurkishLira", "currency-lira"),
        ("PhilippinePeso", "currency-peso"),
        ("GeorgianLari", "currency-lari"),
        ("SaudiRiyal", "currency-riyal"),
        ("Bitcoin", "currency-bitcoin"),
        ("Cent", "currency-cent"),
        ("Castle", "building-castle"),
        ("Church", "building-church"),
        ("Factory", "building-factory"),
        ("Hospital", "building-hospital"),
        ("Store", "building-store"),
        ("Warehouse", "building-warehouse"),
        ("Smile", "mood-smile"),
        ("Frown", "mood-sad"),
        ("Meh", "mood-empty"),
        ("Laugh", "mood-happy"),
        ("Angry", "mood-angry"),
        ("Annoyed", "mood-annoyed"),
        ("Hand", "hand-stop"),
        ("HandMetal", "hand-love-you"),
        ("HandCoins", "coin"),
        ("HandHeart", "heart-handshake"),
        ("Cigarette", "smoking"),
        ("CigaretteOff", "smoking-no"),
        ("FishingHook", "fish-hook"),
        ("BaggageClaim", "trolley"),
        ("Axis3d", "gizmo"),
        ("HatGlasses", "spy"),
        ("PersonStanding", "man"),
        ("Tally1", "tallymark-1"),
        ("Tally2", "tallymark-2"),
        ("Tally3", "tallymark-3"),
        ("Tally4", "tallymark-4"),
        ("Tally5", "tallymarks"),
        ("TestTubeDiagonal", "test-pipe"),
        ("TestTubes", "test-pipe-2"),
        ("ChartCandlestick", "chart-candle"),
        ("ChartGantt", "chart-infographic"),
        ("ChartNoAxesColumn", "chart-histogram"),
        ("FolderClosed", "folders"),
        ("FolderInput", "folder-symlink"),
        ("FolderOutput", "folder-share"),
        ("ClipboardType", "clipboard-typography"),
        ("UserPen", "user-edit"),
        ("PackageX", "package-off"),
        ("TicketX", "ticket-off"),
        ("FilePen", "file-pencil"),
        ("FileSliders", "file-settings"),
        ("FileChartColumn", "file-analytics"),
        ("FileArchive", "file-zip"),
        ("FileUp", "file-upload"),
        ("FileDown", "file-download"),
        ("ListOrdered", "list-numbers"),
        ("Ellipsis", "dots"),
        ("EllipsisVertical", "dots-vertical"),
        ("SlidersHorizontal", "adjustments-horizontal"),
        ("SlidersVertical", "adjustments"),
        ("Badge", "rosette"),
        ("BadgeCheck", "rosette-discount-check"),
        ("BadgeInfo", "info-hexagon"),
        ("MessageSquare", "message"),
        ("MessagesSquare", "messages"),
        ("AirVent", "air-conditioning")
    ];

    // Explicit N-to-1 / semantic fallbacks for shared-offset legacy slots (when Tier 1 could not claim a unique slug).
    private static readonly (string LucideName, string TargetSlug)[] LegacyFallbackMappings =
    [
        ("Trash2", "trash"),
        ("Zap", "bolt"),
        ("ZapOff", "bolt-off"),
        ("GraduationCap", "school"),
        ("CircleCheckBig", "circle-check"),
        ("PencilLine", "pencil"),
        ("FileCodeCorner", "file-code"),
        ("FileImage", "photo"),
        ("FileVideoCamera", "video"),
        ("FileBox", "package"),
        ("FolderPen", "folder-cog"),
        ("KeyRound", "key"),
        ("PanelTop", "layout-navbar"),
        ("SquareMousePointer", "pointer"),
        ("Airplay", "cast"),
        ("ALargeSmall", "letter-case"),
        ("AlignHorizontalDistributeStart", "layout-distribute-horizontal"),
        ("AlignHorizontalDistributeEnd", "layout-distribute-horizontal"),
        ("AlignHorizontalJustifyCenter", "layout-distribute-vertical"),
        ("AlignHorizontalJustifyStart", "align-box-left-middle"),
        ("AlignHorizontalJustifyEnd", "align-box-right-middle"),
        ("AlignVerticalDistributeStart", "layout-distribute-vertical"),
        ("AlignVerticalDistributeEnd", "layout-distribute-vertical"),
        ("AlignVerticalJustifyCenter", "layout-distribute-horizontal"),
        ("AlignVerticalJustifyStart", "align-box-top-center"),
        ("AlignVerticalJustifyEnd", "align-box-bottom-center"),
        ("Ampersands", "ampersand"),
        ("Amphora", "cup"),
        ("Anvil", "hammer"),
        ("Bean", "coffee"),
        ("BeanOff", "coffee-off"),
        ("BicepsFlexed", "barbell"),
        ("Birdhouse", "home"),
        ("Blinds", "window"),
        ("Calendars", "calendar-month"),
        ("CaptionsOff", "badge-cc"),
        ("ChartNoAxesColumnDecreasing", "chart-bar"),
        ("ChartNoAxesColumnIncreasing", "chart-bar"),
        ("ChartNoAxesCombined", "chart-line"),
        ("ChartNoAxesGantt", "chart-infographic"),
        ("ChartSpline", "chart-line"),
        ("CircuitBoard", "cpu-2"),
        ("CookingPot", "soup"),
        ("Croissant", "bread"),
        ("Dam", "building-bridge"),
        ("Dices", "dice"),
        ("Drum", "music"),
        ("Drumstick", "meat"),
        ("Eclipse", "sun-moon"),
        ("EthernetPort", "network"),
        ("FishingRod", "fish-hook"),
        ("Flashlight", "bulb"),
        ("FlashlightOff", "bulb-off"),
        ("GalleryHorizontalEnd", "carousel-horizontal"),
        ("GalleryVerticalEnd", "carousel-vertical"),
        ("GalleryThumbnails", "layout-grid"),
        ("GamepadDirectional", "device-gamepad-3"),
        ("Grid2x2", "layout-grid"),
        ("Grid2x2Check", "layout-grid"),
        ("Grid3x2", "layout-board"),
        ("HandFist", "hand-grab"),
        ("HandHelping", "heart-handshake"),
        ("HandPlatter", "tools-kitchen-2"),
        ("Handbag", "shopping-bag"),
        ("HdmiPort", "plug"),
        ("Heater", "flame"),
        ("HopOff", "beer-off"),
        ("InspectionPanel", "settings"),
        ("LandPlot", "map-2"),
        ("LeafyGreen", "leaf"),
        ("Ligature", "typography"),
        ("Mails", "mail"),
        ("MegaphoneOff", "speakerphone"),
        ("MirrorRectangular", "rectangle"),
        ("MirrorRound", "circle"),
        ("Move3d", "gizmo"),
        ("NotepadText", "notes"),
        ("NotepadTextDashed", "note"),
        ("Origami", "send"),
        ("Panda", "paw"),
        ("PanelsLeftBottom", "layout-board-split"),
        ("PanelsRightBottom", "layout-board"),
        ("PanelsTopLeft", "layout"),
        ("PcCase", "device-desktop"),
        ("Popcorn", "movie"),
        ("RailSymbol", "train"),
        ("Rat", "paw"),
        ("Rows3", "layout-rows"),
        ("Rows4", "layout-rows"),
        ("SaveAll", "device-floppy"),
        ("SaveOff", "device-floppy"),
        ("ShelvingUnit", "archive"),
        ("ShowerHead", "bath"),
        ("Shrimp", "fish"),
        ("Shrub", "plant"),
        ("Spool", "circle-dot"),
        ("Spotlight", "lamp"),
        ("SquircleDashed", "square-rounded"),
        ("StepBack", "player-skip-back"),
        ("StepForward", "player-skip-forward"),
        ("StretchHorizontal", "layout-rows"),
        ("StretchVertical", "layout-columns"),
        ("TimerOff", "alarm-off"),
        ("TimerReset", "restore"),
        ("Torus", "circle-dotted"),
        ("Touchpad", "mouse"),
        ("TouchpadOff", "mouse-off"),
        ("TowelRack", "hanger"),
        ("ToyBrick", "puzzle"),
        ("TramFront", "train"),
        ("Turtle", "paw"),
        ("TypeOutline", "typography"),
        ("UnfoldHorizontal", "arrows-horizontal"),
        ("UnfoldVertical", "arrows-vertical"),
        ("Ungroup", "box-multiple"),
        ("UtensilsCrossed", "tools-kitchen-2"),
        ("UtilityPole", "bolt"),
        ("VibrateOff", "device-mobile-vibration"),
        ("Videotape", "movie"),
        ("Waypoints", "route"),
        ("WholeWord", "space"),
        ("WineOff", "glass-off"),
        ("Worm", "bug"),
        ("ZodiacOphiuchus", "stars")
    ];

    private static readonly (string Source, string Target)[] PhraseSubstitutions =
    [
        ("message-square", "message"),
        ("messages-square", "messages"),
        ("alarm-clock", "alarm"),
        ("sliders-horizontal", "adjustments-horizontal"),
        ("sliders-vertical", "adjustments"),
        ("sliders", "adjustments"),
        ("ellipsis-vertical", "dots-vertical"),
        ("ellipsis", "dots"),
        ("text-align-start", "align-left"),
        ("text-align-end", "align-right"),
        ("text-align-center", "align-center"),
        ("text-align-justify", "align-left-justified"),
        ("list-indent-decrease", "indent-decrease"),
        ("list-indent-increase", "indent-increase"),
        ("indian-rupee", "rupee"),
        ("japanese-yen", "yen"),
        ("pound-sterling", "pound"),
        ("dollar-sign", "dollar"),
        ("russian-ruble", "ruble"),
        ("question-mark", "question"),
        ("check-big", "check"),
        ("chart-column", "chart-bar"),
        ("git-commit-horizontal", "git-commit"),
        ("git-commit-vertical", "git-commit"),
        ("move-horizontal", "arrows-horizontal"),
        ("move-vertical", "arrows-vertical"),
        ("move-diagonal-2", "arrows-diagonal-2"),
        ("move-diagonal", "arrows-diagonal"),
        ("user-round", "user"),
        ("contact-round", "address-book"),
        ("key-round", "key"),
        ("flask-round", "flask")
    ];

    private static readonly Dictionary<string, string[]> TokenSubstitutions = new(StringComparer.Ordinal)
    {
        ["monitor"] = ["device-desktop"],
        ["smartphone"] = ["device-mobile"],
        ["laptop"] = ["device-laptop"],
        ["tablet"] = ["device-tablet"],
        ["tv"] = ["device-tv"],
        ["image"] = ["photo"],
        ["images"] = ["library-photo", "photo"],
        ["mic"] = ["microphone"],
        ["zap"] = ["bolt"],
        ["alert"] = ["exclamation", "alert"],
        ["warning"] = ["exclamation"],
        ["cw"] = ["clockwise"],
        ["ccw"] = ["counter-clockwise", "2"],
        ["pen"] = ["pencil", "edit", "cog"],
        ["house"] = ["home"],
        ["bot"] = ["robot"],
        ["archive"] = ["zip", "archive"],
        ["up"] = ["upload", "up"],
        ["down"] = ["download", "down"],
        ["plus"] = ["add", "plus"],
        ["x"] = ["cancel", "off", "x"],
        ["ban"] = ["cancel", "off"],
        ["slash"] = ["off"],
        ["more"] = ["dots"],
        ["sync"] = ["refresh", "2"]
    };

    private static readonly Dictionary<string, string> PanelMappings = new(StringComparer.Ordinal)
    {
        ["panel-left"] = "layout-sidebar",
        ["panel-left-close"] = "layout-sidebar-left-collapse",
        ["panel-left-open"] = "layout-sidebar-left-expand",
        ["panel-left-dashed"] = "layout-sidebar-inactive",
        ["panel-right"] = "layout-sidebar-right",
        ["panel-right-close"] = "layout-sidebar-right-collapse",
        ["panel-right-open"] = "layout-sidebar-right-expand",
        ["panel-right-dashed"] = "layout-sidebar-right-inactive",
        ["panel-top"] = "layout-navbar",
        ["panel-top-close"] = "layout-navbar-collapse",
        ["panel-top-open"] = "layout-navbar-expand",
        ["panel-top-dashed"] = "layout-navbar-inactive",
        ["panel-bottom"] = "layout-bottombar",
        ["panel-bottom-close"] = "layout-bottombar-collapse",
        ["panel-bottom-open"] = "layout-bottombar-expand",
        ["panel-bottom-dashed"] = "layout-bottombar-inactive"
    };

    private static readonly Dictionary<string, string> ArrowMappings = new(StringComparer.Ordinal)
    {
        ["arrow-big-down-dash"] = "arrow-big-down-line",
        ["arrow-big-left-dash"] = "arrow-big-left-line",
        ["arrow-big-right-dash"] = "arrow-big-right-line",
        ["arrow-big-up-dash"] = "arrow-big-up-line",
        ["arrow-down-to-line"] = "arrow-bar-to-down",
        ["arrow-up-to-line"] = "arrow-bar-to-up",
        ["arrow-left-to-line"] = "arrow-bar-to-left",
        ["arrow-right-to-line"] = "arrow-bar-to-right",
        ["arrow-down-from-line"] = "arrow-bar-down",
        ["arrow-up-from-line"] = "arrow-bar-up",
        ["arrow-left-from-line"] = "arrow-bar-left",
        ["arrow-right-from-line"] = "arrow-bar-right",
        ["arrow-down-01"] = "sort-ascending-numbers",
        ["arrow-down-10"] = "sort-descending-numbers",
        ["arrow-down-a-z"] = "sort-ascending-letters",
        ["arrow-down-z-a"] = "sort-descending-letters",
        ["arrow-up-01"] = "sort-0-9",
        ["arrow-up-10"] = "sort-9-0",
        ["arrow-up-a-z"] = "sort-a-z",
        ["arrow-up-z-a"] = "sort-z-a",
        ["arrow-down-narrow-wide"] = "sort-ascending",
        ["arrow-down-wide-narrow"] = "sort-descending",
        ["arrow-up-narrow-wide"] = "sort-ascending-2",
        ["arrow-up-wide-narrow"] = "sort-descending-2",
        ["arrow-down-up"] = "arrows-down-up",
        ["arrow-up-down"] = "arrows-up-down",
        ["arrow-left-right"] = "arrows-left-right",
        ["arrow-right-left"] = "arrows-right-left"
    };

    public static string SlugToPascalCase(string slug)
    {
        var sb = new StringBuilder(slug.Length);
        foreach (var part in slug.Split('-', StringSplitOptions.RemoveEmptyEntries))
        {
            sb.Append(char.ToUpperInvariant(part[0]));
            if (part.Length > 1)
            {
                sb.Append(part.AsSpan(1));
            }
        }

        if (sb.Length > 0 && char.IsDigit(sb[0]))
        {
            sb.Insert(0, '_');
        }

        return sb.ToString();
    }

    public static CatalogDocument BuildInitialCatalog(
        TablerSourceData source,
        IReadOnlyList<LucideEntry> lucideBaseline,
        IReadOnlySet<string> usedLucideNames)
    {
        var outlineNodes = source.OutlineNodes;
        var filledNodes = source.FilledNodes;
        var allSlugs = outlineNodes.Keys.Union(filledNodes.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var slugSet = new HashSet<string>(allSlugs, StringComparer.Ordinal);
        var pascalToSlug = new Dictionary<string, string>(allSlugs.Length, StringComparer.Ordinal);
        var lowerPascalToSlug = new Dictionary<string, string>(allSlugs.Length, StringComparer.OrdinalIgnoreCase);

        foreach (var slug in allSlugs)
        {
            var pascal = SlugToPascalCase(slug);
            if (!pascalToSlug.TryAdd(pascal, slug))
            {
                throw new InvalidDataException($"PascalCase collision for Tabler slugs '{pascalToSlug[pascal]}' and '{slug}'.");
            }

            lowerPascalToSlug.TryAdd(pascal, slug);
        }

        var bagToSlugs = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var slug in allSlugs)
        {
            var bag = string.Join('\0', slug.Split('-').Order(StringComparer.Ordinal));
            if (!bagToSlugs.TryGetValue(bag, out var list))
            {
                list = [];
                bagToSlugs.Add(bag, list);
            }

            list.Add(slug);
        }

        var tagToSlugs = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var slug in allSlugs)
        {
            if (!source.TagsBySlug.TryGetValue(slug, out var tags))
            {
                continue;
            }

            foreach (var tag in tags)
            {
                if (!tagToSlugs.TryGetValue(tag, out var list))
                {
                    list = [];
                    tagToSlugs.Add(tag, list);
                }

                list.Add(slug);
            }
        }

        var lucideByName = lucideBaseline.ToDictionary(x => x.Name, StringComparer.Ordinal);
        var claimedSlugs = new HashSet<string>(StringComparer.Ordinal);
        var assignedById = new Dictionary<int, CatalogEntry>();

        bool TryAssign(LucideEntry lucide, string candidateSlug, bool isPolarityCheckRequired = false)
        {
            if (assignedById.ContainsKey(lucide.Value) || !slugSet.Contains(candidateSlug))
            {
                return false;
            }

            if (isPolarityCheckRequired && IsNegatedOff(candidateSlug) && !HasLucideNegatedSuffix(PascalToKebab(lucide.Name)))
            {
                return false;
            }

            if (!claimedSlugs.Add(candidateSlug))
            {
                return false;
            }

            assignedById.Add(
                lucide.Value,
                new CatalogEntry(
                    lucide.Value,
                    SlugToPascalCase(candidateSlug),
                    candidateSlug,
                    lucide.Name,
                    outlineNodes.ContainsKey(candidateSlug),
                    filledNodes.ContainsKey(candidateSlug)));
            return true;
        }

        // Pass 1: Exact and case-insensitive PascalCase matches across all Lucide slots.
        foreach (var lucide in lucideBaseline)
        {
            if (pascalToSlug.TryGetValue(lucide.Name, out var exactSlug))
            {
                TryAssign(lucide, exactSlug);
            }
            else if (lowerPascalToSlug.TryGetValue(lucide.Name, out var caseSlug))
            {
                TryAssign(lucide, caseSlug);
            }
        }

        // Pass 2: brand-* prefix matches.
        foreach (var lucide in lucideBaseline)
        {
            if (assignedById.ContainsKey(lucide.Value))
            {
                continue;
            }

            var kebab = PascalToKebab(lucide.Name);
            TryAssign(lucide, $"brand-{kebab}");
        }

        // Pass 3: Explicit 1-to-1 curated mappings (ordered so Everywhere-used icons claim priority).
        foreach (var (lucideName, tablerSlug) in ExplicitMappings)
        {
            if (lucideByName.TryGetValue(lucideName, out var lucide))
            {
                TryAssign(lucide, tablerSlug);
            }
        }

        // Pass 4: Structural transforms, bag-of-words permutations, and unambiguous exact tag matches.
        var remainingLucide = lucideBaseline
            .Where(l => !assignedById.ContainsKey(l.Value))
            .OrderByDescending(l => usedLucideNames.Contains(l.Name))
            .ThenBy(l => l.Value)
            .ToArray();

        foreach (var lucide in remainingLucide)
        {
            if (assignedById.ContainsKey(lucide.Value))
            {
                continue;
            }

            var kebab = PascalToKebab(lucide.Name);
            var bag = string.Join('\0', kebab.Split('-').Order(StringComparer.Ordinal));
            if (bagToSlugs.TryGetValue(bag, out var bagCandidates))
            {
                var unclaimed = bagCandidates.Where(c => !claimedSlugs.Contains(c)).ToArray();
                if (unclaimed.Length == 1 && TryAssign(lucide, unclaimed[0], isPolarityCheckRequired: true))
                {
                    continue;
                }
            }

            var isMatched = false;
            foreach (var candidate in EnumerateStemCandidates(kebab, tagToSlugs, allowLossy: false))
            {
                if (TryAssign(lucide, candidate, isPolarityCheckRequired: true))
                {
                    isMatched = true;
                    break;
                }
            }

            if (isMatched)
            {
                continue;
            }

            if (tagToSlugs.TryGetValue(kebab, out var tagHits))
            {
                var unclaimed = tagHits.Where(c => !claimedSlugs.Contains(c)).Distinct(StringComparer.Ordinal).ToArray();
                if (unclaimed.Length == 1)
                {
                    TryAssign(lucide, unclaimed[0], isPolarityCheckRequired: true);
                }
            }
        }

        // Pass 5: Append all remaining unclaimed Tabler icons in Ordinal PascalCase order starting at 1702.
        var nextId = Math.Max(AppendedStartId, lucideBaseline.Max(x => x.Value) + 1);
        var remainingTabler = allSlugs
            .Where(s => !claimedSlugs.Contains(s))
            .OrderBy(SlugToPascalCase, StringComparer.Ordinal);

        foreach (var slug in remainingTabler)
        {
            assignedById.Add(
                nextId,
                new CatalogEntry(
                    nextId,
                    SlugToPascalCase(slug),
                    slug,
                    null,
                    outlineNodes.ContainsKey(slug),
                    filledNodes.ContainsKey(slug)));
            nextId++;
        }

        // Pass 6 (Tier 2): Resolve shared-offset legacy aliases for remaining unmapped 0..1701 slots.
        var fallbackByLucideName = LegacyFallbackMappings.ToDictionary(x => x.LucideName, x => x.TargetSlug, StringComparer.Ordinal);
        var legacyAliases = new List<LegacySlotAlias>();

        foreach (var lucide in lucideBaseline)
        {
            if (assignedById.ContainsKey(lucide.Value))
            {
                continue;
            }

            string? targetSlug = null;
            if (fallbackByLucideName.TryGetValue(lucide.Name, out var explicitSlug) && slugSet.Contains(explicitSlug))
            {
                targetSlug = explicitSlug;
            }
            else
            {
                var kebab = PascalToKebab(lucide.Name);
                foreach (var candidate in EnumerateStemCandidates(kebab, tagToSlugs, allowLossy: true))
                {
                    if (slugSet.Contains(candidate))
                    {
                        targetSlug = candidate;
                        break;
                    }
                }

                if (targetSlug is null)
                {
                    foreach (var word in kebab.Split('-'))
                    {
                        if (slugSet.Contains(word))
                        {
                            targetSlug = word;
                            break;
                        }
                    }
                }
            }

            if (targetSlug is not null)
            {
                legacyAliases.Add(new LegacySlotAlias(lucide.Value, lucide.Name, targetSlug));
            }
        }

        var orderedIcons = assignedById.Values.OrderBy(e => e.Id).ToList();
        return new CatalogDocument(source.Version, lucideBaseline.Count, orderedIcons, legacyAliases);
    }

    public static CatalogDocument UpdateExistingCatalog(CatalogDocument existing, TablerSourceData source)
    {
        var outlineNodes = source.OutlineNodes;
        var filledNodes = source.FilledNodes;
        var existingBySlug = new Dictionary<string, CatalogEntry>(existing.Icons.Count, StringComparer.Ordinal);
        var updatedIcons = new List<CatalogEntry>(existing.Icons.Count + 256);
        var maxId = AppendedStartId - 1;

        foreach (var entry in existing.Icons.OrderBy(x => x.Id))
        {
            if (!existingBySlug.TryAdd(entry.Slug, entry))
            {
                throw new InvalidDataException($"Duplicate slug '{entry.Slug}' in existing catalog.");
            }

            maxId = Math.Max(maxId, entry.Id);
            updatedIcons.Add(entry with
            {
                HasOutline = outlineNodes.ContainsKey(entry.Slug),
                HasFilled = filledNodes.ContainsKey(entry.Slug)
            });
        }

        var newSlugs = outlineNodes.Keys
            .Union(filledNodes.Keys, StringComparer.Ordinal)
            .Where(slug => !existingBySlug.ContainsKey(slug))
            .OrderBy(SlugToPascalCase, StringComparer.Ordinal);

        var nextId = maxId + 1;
        foreach (var slug in newSlugs)
        {
            updatedIcons.Add(
                new CatalogEntry(
                    nextId++,
                    SlugToPascalCase(slug),
                    slug,
                    null,
                    outlineNodes.ContainsKey(slug),
                    filledNodes.ContainsKey(slug)));
        }

        return new CatalogDocument(
            source.Version,
            existing.LucideBaselineCount,
            updatedIcons,
            existing.LegacyAliases ?? []);
    }

    private static IEnumerable<string> EnumerateStemCandidates(
        string kebab,
        IReadOnlyDictionary<string, List<string>> tagToSlugs,
        bool allowLossy)
    {
        var emitted = new HashSet<string>(StringComparer.Ordinal);
        var queue = new List<string>();

        void Add(string raw)
        {
            var normalized = CollapseHyphensRegex().Replace(raw, "-").Trim('-');
            if (normalized.Length > 0 && emitted.Add(normalized))
            {
                queue.Add(normalized);
            }
        }

        void CollectCore(string current)
        {
            Add(current);
            Add($"brand-{current}");

            if (ClockRegex().Match(current) is { Success: true } clockMatch)
            {
                Add($"clock-hour-{clockMatch.Groups[1].Value}");
            }

            if (HeadingRegex().Match(current) is { Success: true } headingMatch)
            {
                Add($"h-{headingMatch.Groups[1].Value}");
            }

            if (TallyRegex().Match(current) is { Success: true } tallyMatch)
            {
                Add($"tallymark-{tallyMatch.Groups[1].Value}");
            }

            if (PanelMappings.TryGetValue(current, out var panelTarget))
            {
                Add(panelTarget);
            }

            if (ArrowMappings.TryGetValue(current, out var arrowTarget))
            {
                Add(arrowTarget);
            }

            if (current.StartsWith("move-", StringComparison.Ordinal))
            {
                Add($"arrows-move-{current[5..]}");
                Add($"arrows-{current[5..]}");
            }

            foreach (var wrap in new[] { "square", "circle", "octagon", "triangle", "hexagon", "diamond" })
            {
                var prefix = wrap + "-";
                if (!current.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                var inner = current[prefix.Length..];
                Add($"{inner}-{wrap}");
                if (inner.StartsWith("arrow-out-", StringComparison.Ordinal))
                {
                    var dir = inner[10..];
                    Add($"arrow-{dir}-{wrap}");
                    Add($"{wrap}-arrow-{dir}");
                }

                if (allowLossy)
                {
                    Add(inner);
                }
            }

            if (current.StartsWith("badge-", StringComparison.Ordinal))
            {
                var inner = current[6..];
                Add($"rosette-discount-{inner}");
                if (allowLossy)
                {
                    Add("rosette-discount");
                    Add("rosette");
                }
            }

            foreach (var (src, dst) in PhraseSubstitutions)
            {
                if (current.Contains(src, StringComparison.Ordinal))
                {
                    Add(current.Replace(src, dst, StringComparison.Ordinal));
                }
            }

            if (current.StartsWith("monitor-", StringComparison.Ordinal))
            {
                Add($"device-desktop-{current[8..]}");
            }

            if (current.StartsWith("image-", StringComparison.Ordinal))
            {
                Add($"photo-{current[6..]}");
            }

            var parts = current.Split('-');
            for (var i = 0; i < parts.Length; i++)
            {
                if (!TokenSubstitutions.TryGetValue(parts[i], out var alternatives))
                {
                    continue;
                }

                foreach (var alt in alternatives)
                {
                    var copy = (string[])parts.Clone();
                    copy[i] = alt;
                    Add(string.Join('-', copy));

                    if (copy[0] is "square" or "circle" or "octagon" or "triangle")
                    {
                        Add($"{string.Join('-', copy.Skip(1))}-{copy[0]}");
                    }
                }
            }
        }

        CollectCore(kebab);

        if (allowLossy)
        {
            var stripped = LossyModifierRegex().Replace(kebab, string.Empty);
            if (stripped != kebab)
            {
                CollectCore(stripped);
            }

            if (tagToSlugs.TryGetValue(kebab, out var tagHits))
            {
                foreach (var hit in tagHits)
                {
                    Add(hit);
                }
            }

            var head = stripped;
            while (head.LastIndexOf('-') is > 0 and var dashIndex)
            {
                head = head[..dashIndex];
                CollectCore(head);
            }

            var segments = kebab.Split('-');
            for (var i = 1; i < segments.Length; i++)
            {
                CollectCore(string.Join('-', segments.Skip(i)));
            }
        }

        return queue;
    }

    private static bool IsNegatedOff(string slug) =>
        slug.EndsWith("-off", StringComparison.Ordinal) || slug.EndsWith("-no", StringComparison.Ordinal);

    private static bool HasLucideNegatedSuffix(string kebab) =>
        kebab.EndsWith("-off", StringComparison.Ordinal) ||
        kebab.EndsWith("-slash", StringComparison.Ordinal) ||
        kebab.EndsWith("-ban", StringComparison.Ordinal) ||
        kebab.EndsWith("-no", StringComparison.Ordinal) ||
        kebab.EndsWith("-x", StringComparison.Ordinal);

    private static string PascalToKebab(string pascal)
    {
        var s1 = BoundaryLowerUpperRegex().Replace(pascal, "$1-$2");
        var s2 = BoundaryAcronymRegex().Replace(s1, "$1-$2");
        var s3 = BoundaryDigitRegex().Replace(s2, "$1-$2");
        var s4 = PreserveGridDimensionsRegex().Replace(s3, "$1x$2");
        var s5 = PreserveDimensionSuffixRegex().Replace(s4, "-$1d");
        return s5.ToLowerInvariant();
    }

    [GeneratedRegex(@"^clock-(\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex ClockRegex();

    [GeneratedRegex(@"^heading-(\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^tally-(\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex TallyRegex();

    [GeneratedRegex(@"-+", RegexOptions.CultureInvariant)]
    private static partial Regex CollapseHyphensRegex();

    [GeneratedRegex(@"-(corner|inside|big|dashed|line|round|2|3|4)\b", RegexOptions.CultureInvariant)]
    private static partial Regex LossyModifierRegex();

    [GeneratedRegex(@"([a-z0-9])([A-Z])", RegexOptions.CultureInvariant)]
    private static partial Regex BoundaryLowerUpperRegex();

    [GeneratedRegex(@"([A-Z]+)([A-Z][a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex BoundaryAcronymRegex();

    [GeneratedRegex(@"([a-zA-Z])([0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex BoundaryDigitRegex();

    [GeneratedRegex(@"(\d)-x-(\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PreserveGridDimensionsRegex();

    [GeneratedRegex(@"-(\d)-d\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PreserveDimensionSuffixRegex();
}
