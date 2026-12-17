using Microsoft.CodeAnalysis;
using static Microsoft.CodeAnalysis.DiagnosticSeverity;
using static Rocket.Surgery.Airframe.Analyzers.Category;

namespace Rocket.Surgery.Airframe.Analyzers;

internal static class Descriptions
{
    public static readonly DiagnosticDescriptor RSA0001 = new(
        id: "RSA0001",
        title: "Do not expose a plain setter on a non-nullable reference type auto-property",
        messageFormat: "'{0}' is a non-nullable reference type auto-property with a public setter; use 'init' (or 'required init', or a positional record parameter) instead",
        nameof(Nullability),
        defaultSeverity: Info,
        isEnabledByDefault: true,
        description: "A public or protected auto-property of non-nullable reference type with a plain 'set' can be reassigned to null by any external caller at any time after construction, silently invalidating the non-null guarantee the compiler checked only at construction - CS8618 verifies only that a constructor exits with a non-null value, never what happens to the property afterward. Use 'init', 'required init', or a positional record parameter so the property can only be set once, at construction. Excluded: an override or explicit interface implementation, since neither author chose that member's mutability, and any property carrying a [Reactive] attribute, since a bindable view-model property is expected to be externally mutable by design.");

    public static readonly DiagnosticDescriptor RSA0002 = new(
        id: "RSA0002",
        title: "Do not return a nullable collection",
        messageFormat: "'{0}' returns a nullable collection; return an empty collection instead of null",
        nameof(Nullability),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "A public or protected member that returns a nullable collection type forces every caller across that boundary to null-check before it can enumerate. Return an empty collection - Array.Empty<T>(), Enumerable.Empty<T>(), or a collection expression - instead of null.");

    public static readonly DiagnosticDescriptor RSA0003 = new(
        id: "RSA0003",
        title: "Do not return a nullable task",
        messageFormat: "'{0}' returns a nullable {1}; a task represents a completion and should never itself be null",
        nameof(Nullability),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "A public or protected member that declares a nullable Task, Task<T>, ValueTask, or ValueTask<T> return type forces every caller to null-check the task itself before awaiting it. Return Task.CompletedTask or Task.FromResult instead. This does not apply to Task<T?>, where only the completed result is nullable.");

    public static readonly DiagnosticDescriptor RSA0004 = new(
        id: "RSA0004",
        title: "Null-forgiving operator used too many times in one member",
        messageFormat: "'{0}' uses the null-forgiving operator (!) {1} times; more than {2} in a single member suggests a suppressed design defect rather than a fix",
        nameof(Nullability),
        defaultSeverity: Info,
        isEnabledByDefault: true,
        description: "The null-forgiving operator overrides the compiler's nullable flow analysis one expression at a time, so no single use is ever wrong on its own; density is the signal. A member relying on it more than the configured threshold - default 3, configurable with the rsa0004_max_null_forgiving_operators editorconfig key - is suppressing a design defect rather than fixing it. A '!' immediately before 'is' or an 'is' pattern is not counted, since a type test ignores nullability and the built-in IDE0080 already reports that exact shape individually. There is no code fix: there is nothing mechanical to apply, since the fix is a design change only the author can make.");

    public static readonly DiagnosticDescriptor RSA0005 = new(
        id: "RSA0005",
        title: "Do not use ?., ??, or ??= where flow analysis already proves the operand non-null",
        messageFormat: "'{0}' is proven non-null at this point; the null-conditional or null-coalescing operator here is defensive noise",
        nameof(Nullability),
        defaultSeverity: Info,
        isEnabledByDefault: true,
        description: "The null-conditional operator (?.), null-coalescing operator (??), and null-coalescing assignment (??=) exist to handle a value that might be null. When the compiler's own nullable flow analysis has already proven the operand can't be null at this point - typically after an earlier null check, a narrowing assignment, or a pattern match - the operator isn't handling anything; it's defensive code masking that the value's nullability was already resolved. This targets only an operand whose declared type is itself nullable-annotated - not an operand that was never nullable in the first place, and not one in a nullable-oblivious region, where flow state isn't meaningfully tracked. Adjacent to the built-in IDE0031 (use null propagation), which suggests adding ?./?? where a value can be null; this rule looks the opposite direction, at a place one is used where the value provably cannot be.");

    public static readonly DiagnosticDescriptor RSA0006 = new(
        id: "RSA0006",
        title: "Do not use a nullable boolean to model three states",
        messageFormat: "'{0}' is a nullable bool; a named enum expresses the three states more clearly than true, false, and null",
        nameof(Nullability),
        defaultSeverity: Info,
        isEnabledByDefault: true,
        description: "A public or protected bool? property is often modeling three states, not two, with true, false, and null each carrying a distinct meaning. A named enum expresses those states explicitly instead of relying on the reader to know what null means here. An override and an explicit interface implementation are excluded, since neither author chose that member's type - the enum change belongs at the origin of the contract instead.");

    public static readonly DiagnosticDescriptor RSA0007 = new(
        id: "RSA0007",
        title: "Use null instead of default for a nullable reference type",
        messageFormat: "This targets '{0}', a nullable reference type; use 'null' instead of 'default'",
        nameof(Nullability),
        defaultSeverity: Info,
        isEnabledByDefault: true,
        description: "'default' and 'default(T)' evaluate to null for a nullable reference type, but disguise that fact behind a keyword that means something different for a value type - a real, non-null default. Use 'null' directly wherever the target is already a nullable reference type: a parameter default, a field or property initializer, a return, an assignment, or a generic context resolved to a nullable reference type. Adjacent to IDE0034 (simplify default(T) to default), which only simplifies syntax between two forms of default and never suggests null; the two converge on null for a reference-typed target rather than conflicting.");

    public static readonly DiagnosticDescriptor RSA0008 = new(
        id: "RSA0008",
        title: "Do not disable or restore the nullable context in source",
        messageFormat: "'#nullable {0}' leaves the nullable annotation state of the code that follows unknown; enable nullable at file or project scope instead",
        nameof(Nullability),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "'#nullable disable' and '#nullable restore' - when either affects annotations, not warnings alone - leave the code that follows in an oblivious nullable context, where a reference type carries no annotation at all rather than a definite nullable or non-nullable one. RSA0001, RSA0002, RSA0003, RSA0005, RSA0006, RSA0007, and RSA0009 all read a type's NullableAnnotation - RSA0005 its flow state as well - to decide whether to report, and none of them can tell a legitimately non-nullable reference type apart from one whose annotation state was never tracked - so a disabled or restored context silently defeats every one of them for the rest of the file. '#nullable disable warnings' and '#nullable restore warnings' are not reported: they affect only warnings, and leave the annotation context itself untouched.");

    public static readonly DiagnosticDescriptor RSA0009 = new(
        id: "RSA0009",
        title: "Do not declare a nullable reference return type on an abstraction member",
        messageFormat: "'{0}' is abstract, virtual, or an interface member; its nullable reference return type is forced onto every override and implementation",
        nameof(Nullability),
        defaultSeverity: Info,
        isEnabledByDefault: false,
        description: "An abstract, virtual, or interface member that declares a nullable reference return type forces that nullability onto every override and every implementation, irreversibly - none of them chose it. Disabled by default: locating a layer boundary where a nullable abstraction is genuinely the wrong call requires project-specific configuration this analyzer does not have. A collection-shaped or task-shaped return type is excluded here, since RSA0002 and RSA0003 already report those at Warning severity; this rule covers everything else.");

    public static readonly DiagnosticDescriptor RSA1001 =
        new(
            "RSA1001",
            "Use expression lambda overload",
            "Use expression lambda overload for property {0}",
            nameof(Usage),
            Warning,
            true);

    public static readonly DiagnosticDescriptor RSA1002 =
        new(
            "RSA1002",
            "Unsupported expression type.",
            "Provide a well-formed lambda expression",
            nameof(Usage),
            Error,
            true);

    public static readonly DiagnosticDescriptor RSA1003 =
        new(
            "RSA1003",
            "Out parameter assignment",
            "Use the out parameter overload",
            nameof(Usage),
            Error,
            true);

    public static readonly DiagnosticDescriptor RSA1004 =
        new(
            "RSA1004",
            "Unsupported expression missing member access prefix.",
            "Provide a well-formed lambda expression",
            nameof(Usage),
            Error,
            true);

    public static readonly DiagnosticDescriptor RSA1005 = new(
        id: "RSA1005",
        title: "Consider specifying a scheduler for better control over execution timing",
        messageFormat: "Method '{0}' has an overload that accepts an IScheduler parameter. Consider using it for better testability and control over execution timing.",
        nameof(Usage),
        defaultSeverity: Info,
        isEnabledByDefault: true,
        description: "Reactive Extension methods that have scheduler overloads should explicitly specify a scheduler for better testability and predictable behavior.");

    public static readonly DiagnosticDescriptor RSA1006 =
        new(
            "RSA1006",
            "Multiple attempts to subscribe on a thread scheduler",
            "SubscribeOn only supports a single use per pipeline",
            nameof(Usage),
            Info,
            true);

    public static readonly DiagnosticDescriptor RSA1007 = new DiagnosticDescriptor(
        "RSA1007",
        "Use Invoke method for function calls",
        "Use the Invoke() method to call functions instead of using parentheses: '{0}'",
        nameof(Usage),
        Warning,
        true,
        "Functions should be called using the .Invoke() method rather than parentheses.");

    public static readonly DiagnosticDescriptor RSA1010 = new(
        id: "RSA1010",
        title: "Bind DynamicData changesets on the UI thread",
        messageFormat: "'{0}' should be preceded by ObserveOn to ensure the bound collection updates on the UI thread",
        nameof(Usage),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "DynamicData's Bind operator writes changeset updates directly into a UI-bound collection; without an ObserveOn call earlier in the chain, those updates can arrive off the UI thread and corrupt the bound collection.");

    public static readonly DiagnosticDescriptor RSA2001 = new(
        id: "RSA2001",
        title: "Constructors should appear before other members",
        messageFormat: "'{0}' ({1}) should appear before '{2}' ({3})",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "Constructors and destructors are declared first, whatever their accessibility, so the ways a type can be created lead the file.");

    public static readonly DiagnosticDescriptor RSA2002 = new(
        id: "RSA2002",
        title: "Private members should appear after non-private members",
        messageFormat: "'{0}' ({1}) should appear before '{2}' ({3})",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "A type's public surface is declared before its implementation details, so a reader meets the contract before the machinery.");

    public static readonly DiagnosticDescriptor RSA2003 = new(
        id: "RSA2003",
        title: "Members should be ordered by kind",
        messageFormat: "'{0}' ({1}) should appear before '{2}' ({3})",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "Within a group, members are declared in the order fields, events, properties, indexers, methods, operators, nested types. Within the private group specifically, fields sink below every other kind instead of leading it, since a private field is implementation detail backing the members above it.");

    public static readonly DiagnosticDescriptor RSA2004 = new(
        id: "RSA2004",
        title: "Members should be ordered by access",
        messageFormat: "'{0}' ({1}) should appear before '{2}' ({3})",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "Within a kind, members are declared in the order public, internal, protected internal, protected, private protected, private.");

    public static readonly DiagnosticDescriptor RSA2005 = new(
        id: "RSA2005",
        title: "Static members should appear before instance members",
        messageFormat: "'{0}' ({1}) should appear before '{2}' ({3})",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "Within a kind and accessibility, static members are declared before instance members.");

    public static readonly DiagnosticDescriptor RSA2006 = new(
        id: "RSA2006",
        title: "Constant fields should appear before non-constant fields",
        messageFormat: "'{0}' ({1}) should appear before '{2}' ({3})",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "Constant fields are declared before other fields of the same accessibility.");

    public static readonly DiagnosticDescriptor RSA2007 = new(
        id: "RSA2007",
        title: "Readonly fields should appear before mutable fields",
        messageFormat: "'{0}' ({1}) should appear before '{2}' ({3})",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "Readonly fields are declared before mutable fields of the same accessibility, so a reader sees what cannot change first.");

    public static readonly DiagnosticDescriptor RSA2008 = new(
        id: "RSA2008",
        title: "File should contain a single type",
        messageFormat: "Move '{0}' to its own file",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "A file declares one top level type, so a type can be found from its file name alone.");

    public static readonly DiagnosticDescriptor RSA2009 = new(
        id: "RSA2009",
        title: "File name should match the first type name",
        messageFormat: "File name '{0}' does not match the first type declared in it, '{1}'",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "A file is named for the type it declares, so a type can be found from its file name alone.");

    public static readonly DiagnosticDescriptor RSA2010 = new(
        id: "RSA2010",
        title: "Do not use regions",
        messageFormat: "Remove the region directive",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "Regions hide code rather than organize it, and a region directive travels with the member below it.");

    public static readonly DiagnosticDescriptor RSA2011 = new(
        id: "RSA2011",
        title: "Declare accessibility explicitly",
        messageFormat: "Declare an accessibility modifier for '{0}'",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "Accessibility is stated rather than inferred from the C# default, so the declared surface of a type is unambiguous.");

    public static readonly DiagnosticDescriptor RSA2012 = new(
        id: "RSA2012",
        title: "Conditional compilation should not span member declarations",
        messageFormat: "Move the conditional compilation inside the members it guards, or split '{0}' across per-target files",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "A directive wrapping member declarations hides part of a type's surface and stops the reorder.");

    public static readonly DiagnosticDescriptor RSA2013 = new(
        id: "RSA2013",
        title: "Line exceeds the maximum length",
        messageFormat: "Line is {0} characters long; the maximum is {1}",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "Lines stay inside the margin set by the max_line_length editorconfig key, measured by code content alone — a trailing comment or an XML doc/comment line does not count. The rule is silent where that key is absent or off.");

    public static readonly DiagnosticDescriptor RSA2014 = new(
        id: "RSA2014",
        title: "Provide a summary for public abstractions",
        messageFormat: "'{0}' has no XML documentation summary",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "An interface, an abstract type, and the abstract or interface members they declare are a contract other code is written against, so each carries a <summary> a reader can act on without opening an implementation.");

    public static readonly DiagnosticDescriptor RSA2015 = new(
        id: "RSA2015",
        title: "Provide <inheritdoc/> on members that implement or override an abstraction",
        messageFormat: "'{0}' implements or overrides a documented member; add <inheritdoc/>",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "A member that implements an interface member or overrides an abstract member fulfils a contract documented at its source, so it is never left undocumented: it points back there with <inheritdoc/>, or carries a <summary> of its own.");

    public static readonly DiagnosticDescriptor RSA2016 = new(
        id: "RSA2016",
        title: "Remove redundant type alias",
        messageFormat: "Type alias '{0}' is redundant; remove the using directive",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "A same-name type alias is unnecessary when every reference still binds to the same type without it.",
        helpLinkUri: "https://github.com/RocketSurgeonsGuild/Airframe/blob/main/src/CodeAnalysis/docs/RSA2016.md");

    public static readonly DiagnosticDescriptor RSA2017 = new(
        id: "RSA2017",
        title: "Chop the construct completely",
        messageFormat: "Chop this {0} completely: put each item on its own line",
        nameof(Design),
        defaultSeverity: Warning,
        isEnabledByDefault: true,
        description: "Once a list is chopped, every item goes on its own line and any list of two or more items directly inside it is chopped too. A fluent chain with a call of two or more arguments puts every call on its own line and chops those arguments. The rule is independent of max_line_length.",
        helpLinkUri: "https://github.com/RocketSurgeonsGuild/Airframe/blob/main/src/CodeAnalysis/docs/RSA2017.md");

    public static readonly DiagnosticDescriptor RSA3001 =
        new(
            "RSA3001",
            "Subscription not disposed",
            "Consider use of DisposeWith to clean up subscriptions",
            nameof(Performance),
            Warning,
            true);

    public static readonly DiagnosticDescriptor RSA3002 =
        new(
            "RSA3002",
            "Lambda expression can be made static",
            "Lambda expression can be made static to prevent accidental variable capture",
            nameof(Performance),
            Warning,
            true,
            "Lambda expressions and anonymous methods that do not capture enclosing variables or instance state can be marked as static.");

    public static readonly DiagnosticDescriptor RSA3003 =
        new(
            "RSA3003",
            "Lambda expression captures state and allocates a closure",
            "Lambda expression captures state and allocates a closure",
            nameof(Performance),
            Info,
            true,
            "Lambda expressions that capture a local variable or instance state, including implicit access to 'this', allocate a closure on every invocation.");

    public static readonly DiagnosticDescriptor RSA3004 =
        new(
            "RSA3004",
            "Provide an explicit scheduler for AutoRefresh",
            "AutoRefresh re-evaluates on every change; provide an explicit IScheduler to control where that work runs (e.g. off the UI thread on a task pool)",
            nameof(Performance),
            Warning,
            true,
            "AutoRefresh re-evaluates its selector on every property change notification. Without an explicit scheduler that work runs wherever the source notifications originate, which is often the UI thread.");

    public static readonly DiagnosticDescriptor RSA3005 =
        new(
            "RSA3005",
            "AutoRefresh already applied for this property",
            "AutoRefresh is already applied for this property earlier in the chain",
            nameof(Performance),
            Warning,
            true,
            "Applying AutoRefresh more than once for the same property within the same observable chain re-evaluates that property redundantly.");

    public static readonly DiagnosticDescriptor RSA3006 =
        new(
            "RSA3006",
            "Use Observable.Create instead of Observable.FromEvent",
            "'{0}' is slower than an equivalent Observable.Create; subscribe to the event directly",
            nameof(Performance),
            Warning,
            true,
            "Observable.FromEvent and Observable.FromEventPattern route every subscription through an internal event producer that takes a lock, reference-counts a shared session, captures the current SynchronizationContext for adding and removing the handler, and allocates conversion delegates. Several overloads resolve the event or build the conversion delegate through reflection, which is slow and not trimming or AOT safe. An Observable.Create that adds and removes the handler directly avoids all of that.");
}