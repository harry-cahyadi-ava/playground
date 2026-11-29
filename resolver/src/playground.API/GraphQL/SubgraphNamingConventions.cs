using playground.API.GraphQL.Types;
using HotChocolate.Types;
using HotChocolate.Types.Descriptors;

namespace playground.API.GraphQL;

/// <summary>
/// Lets C# names dictate the schema names without naming attributes. C# interfaces carry the conventional
/// <c>I</c> prefix, which is dropped for the GraphQL unions and interfaces they map to
/// (e.g. <see cref="IReceiptResponse"/> becomes <c>ReceiptResponse</c> and <see cref="IError"/> becomes <c>Error</c>).
/// </summary>
public sealed class SubgraphNamingConventions : DefaultNamingConventions
{
    public override string GetTypeName(Type type, TypeKind kind)
    {
        var name = base.GetTypeName(type, kind);

        return type.IsInterface
            && kind is TypeKind.Union or TypeKind.Interface
            && name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1])
                ? name[1..]
                : name;
    }
}
