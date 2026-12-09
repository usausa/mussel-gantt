namespace MusselGantt.Internal;

using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

internal static class BoundMembers
{
    public static PropertyInfo PropertyOf(LambdaExpression expression, Type type, string parameterName)
    {
        var body = expression.Body;
        if ((body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked, Operand: MemberExpression { Member: PropertyInfo converted } }) && (converted.PropertyType != type))
        {
            throw new ArgumentException($"The property '{converted.Name}' must be of the type {Describe(type)}.", parameterName);
        }

        if ((body is not MemberExpression { Member: PropertyInfo property } member) || (member.Expression != expression.Parameters[0]))
        {
            throw new ArgumentException("The expression must be a property of the parameter, such as x => x.Name.", parameterName);
        }

        return property;
    }

    public static (string Name, Func<TItem, TValue> Getter, Action<TItem, TValue> Setter) Accessors<TItem, TValue>(Expression<Func<TItem, TValue>> expression)
        where TItem : class
    {
        var property = PropertyOf(expression, typeof(TValue), nameof(expression));
        if ((property.GetMethod is not { IsPublic: true } get) || (property.SetMethod is not { IsPublic: true } set) || IsInitOnly(set))
        {
            throw new ArgumentException($"The property '{property.Name}' needs a public getter and setter.", nameof(expression));
        }

        return (property.Name, get.CreateDelegate<Func<TItem, TValue>>(), set.CreateDelegate<Action<TItem, TValue>>());
    }

    private static bool IsInitOnly(MethodInfo setter) =>
        Array.Exists(setter.ReturnParameter.GetRequiredCustomModifiers(), static x => x == typeof(IsExternalInit));

    private static string Describe(Type type) =>
        Nullable.GetUnderlyingType(type) is { } underlying ? underlying.Name + "?" : type.Name;
}

internal sealed class BoundSlot<TItem, TModel>
    where TItem : class
{
    private readonly Func<TItem, TModel> read;

    private readonly Func<TItem, TModel, bool> write;

    private BoundSlot(string name, Func<TItem, TModel> read, Func<TItem, TModel, bool> write)
    {
        Name = name;
        this.read = read;
        this.write = write;
    }

    public string Name { get; }

    public static BoundSlot<TItem, TModel> Of(Expression<Func<TItem, TModel>> expression)
    {
        var (name, getter, setter) = BoundMembers.Accessors(expression);
        return new BoundSlot<TItem, TModel>(name, getter, (item, value) => Set(getter, setter, item, value));
    }

    public static BoundSlot<TItem, TModel> Of<TValue>(Expression<Func<TItem, TValue>> expression, Func<TValue, TModel> toModel, Func<TModel, TValue, TValue> fromModel)
    {
        var (name, getter, setter) = BoundMembers.Accessors(expression);
        return new BoundSlot<TItem, TModel>(name, item => toModel(getter(item)), (item, value) => Set(getter, setter, item, fromModel(value, getter(item))));
    }

    public TModel Read(TItem item) => read(item);

    public bool Write(TItem item, TModel value) => write(item, value);

    private static bool Set<TValue>(Func<TItem, TValue> getter, Action<TItem, TValue> setter, TItem item, TValue value)
    {
        if (EqualityComparer<TValue>.Default.Equals(getter(item), value))
        {
            return false;
        }

        setter(item, value);
        return true;
    }
}

[Flags]
internal enum BoundDateParts
{
    None = 0,
    Start = 1,
    Finish = 2,
    Deadline = 4,
    Constraint = 8
}

internal static class BoundDates
{
    public static DateTime ToDateTime(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);

    public static DateTime? ToDateTime(DateOnly? date) => date?.ToDateTime(TimeOnly.MinValue);

    public static DateOnly ToDate(DateTime value) => DateOnly.FromDateTime(value);

    public static DateOnly? ToDate(DateTime? value) => value is { } time ? DateOnly.FromDateTime(time) : null;

    public static DateTime Resolve(WorkCalendar work, DateTime value, bool dated, bool finish, DateTime? current, DateTime? from)
    {
        if (!dated)
        {
            return value;
        }

        var day = DateOnly.FromDateTime(value);
        return (current is { } time) && (day == DateOnly.FromDateTime(DateOf(time, from))) ? time : work.Place(day, finish);
    }

    public static DateTime? Resolve(WorkCalendar work, DateTime? value, bool dated, bool finish, DateTime? current, DateTime? from) =>
        value is { } time ? Resolve(work, time, dated, finish, current, from) : null;

    public static DateTime DateOf(DateTime value, DateTime? from) =>
        (from is { } start ? Dates.FinishDay(start, value) : DateOnly.FromDateTime(value)).ToDateTime(TimeOnly.MinValue);
}

internal sealed class BoundId<TItem>
    where TItem : class
{
    private readonly BoundSlot<TItem, string?> slot;

    private readonly Func<string, bool> canHold;

    private readonly Func<string>? create;

    private BoundId(BoundSlot<TItem, string?> slot, Func<string, bool> canHold, Func<string>? create)
    {
        this.slot = slot;
        this.canHold = canHold;
        this.create = create;
    }

    public string Name => slot.Name;

    public static BoundId<TItem> Of(Expression<Func<TItem, string?>> expression) =>
        new(BoundSlot<TItem, string?>.Of(expression, static x => String.IsNullOrEmpty(x) ? null : x, static (x, _) => x), static _ => true, GanttIds.Create);

    public static BoundId<TItem> Of(Expression<Func<TItem, int>> expression) =>
        new(BoundSlot<TItem, string?>.Of(expression, static x => x == 0 ? null : Text(x), static (x, _) => x is null ? 0 : Int32.Parse(x, CultureInfo.InvariantCulture)), CanHoldInt32, null);

    public static BoundId<TItem> Of(Expression<Func<TItem, long>> expression) =>
        new(BoundSlot<TItem, string?>.Of(expression, static x => x == 0 ? null : Text(x), static (x, _) => x is null ? 0 : Int64.Parse(x, CultureInfo.InvariantCulture)), CanHoldInt64, null);

    public static BoundId<TItem> Of(Expression<Func<TItem, Guid>> expression) =>
        new(BoundSlot<TItem, string?>.Of(expression, static x => x == Guid.Empty ? null : Text(x), static (x, _) => x is null ? Guid.Empty : Guid.ParseExact(x, "D")), CanHoldGuid, static () => Text(Guid.NewGuid()));

    public static BoundId<TItem> Of(Expression<Func<TItem, int?>> expression) =>
        new(BoundSlot<TItem, string?>.Of(expression, static x => x is { } value ? Text(value) : null, static (x, _) => x is null ? null : Int32.Parse(x, CultureInfo.InvariantCulture)), CanHoldInt32, null);

    public static BoundId<TItem> Of(Expression<Func<TItem, long?>> expression) =>
        new(BoundSlot<TItem, string?>.Of(expression, static x => x is { } value ? Text(value) : null, static (x, _) => x is null ? null : Int64.Parse(x, CultureInfo.InvariantCulture)), CanHoldInt64, null);

    public static BoundId<TItem> Of(Expression<Func<TItem, Guid?>> expression) =>
        new(BoundSlot<TItem, string?>.Of(expression, static x => x is { } value ? Text(value) : null, static (x, _) => x is null ? null : Guid.ParseExact(x, "D")), CanHoldGuid, null);

    public string? Read(TItem item) => slot.Read(item);

    public bool CanHold(string id) => canHold(id);

    public bool Write(TItem item, string? id) => slot.Write(item, id);

    public string? Create() => create?.Invoke();

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(Guid value) => value.ToString("D");

    private static bool CanHoldInt32(string id) =>
        Int32.TryParse(id, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) && (value != 0) && String.Equals(Text(value), id, StringComparison.Ordinal);

    private static bool CanHoldInt64(string id) =>
        Int64.TryParse(id, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) && (value != 0) && String.Equals(Text(value), id, StringComparison.Ordinal);

    private static bool CanHoldGuid(string id) =>
        Guid.TryParseExact(id, "D", out var value) && (value != Guid.Empty) && String.Equals(Text(value), id, StringComparison.Ordinal);
}

internal sealed class BoundList<TSource, TItem>
    where TSource : class
    where TItem : class
{
    private readonly Func<TSource, IList<TItem>?> getter;

    private BoundList(string name, Func<TSource, IList<TItem>?> getter)
    {
        Name = name;
        this.getter = getter;
    }

    public string Name { get; }

    public static BoundList<TSource, TItem> Of(Expression<Func<TSource, IList<TItem>>> expression)
    {
        var body = expression.Body;
        while (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unary)
        {
            body = unary.Operand;
        }

        if ((body is not MemberExpression { Member: PropertyInfo property } member) || (member.Expression != expression.Parameters[0]) || (property.GetMethod is not { IsPublic: true } get))
        {
            throw new ArgumentException("The expression must be a property of the parameter, such as x => x.Tasks.", nameof(expression));
        }

        return property.PropertyType == typeof(IList<TItem>)
            ? new BoundList<TSource, TItem>(property.Name, get.CreateDelegate<Func<TSource, IList<TItem>?>>())
            : new BoundList<TSource, TItem>(property.Name, source => property.GetValue(source, BindingFlags.DoNotWrapExceptions, null, null, null) as IList<TItem>);
    }

    public IList<TItem>? Get(TSource source) => getter(source);
}
