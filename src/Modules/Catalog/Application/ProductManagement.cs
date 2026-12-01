using Nstech.Shared.Application;
using Nstech.Shared.Core;
using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Catalog.Application;

public sealed record ProductResponse(Guid ProductId, string Name, decimal UnitPrice, string Currency);

public sealed record CreateProductRequest(string Name, decimal? UnitPrice, string Currency, int InitialQuantity = 0);
public sealed record UpdateProductRequest(string Name, decimal? UnitPrice, string Currency);

internal static class ProductValidation
{
    internal static readonly Error NotFound = new("product.not_found", "Produto não encontrado.", ErrorType.NotFound);

    internal static Result<ProductResponse> Validate(Guid id, string name, decimal? price, string currency, int initialQuantity = 0)
    {
        var errors = new Dictionary<string, string[]>();
        if (!RecordName.IsValid(name))
            errors["name"] = ["Informe um nome com até 200 caracteres, sem caracteres de controle."];
        if (price is null or < 0 or > 9_999_999_999_999_999.99m || decimal.Round(price.Value, 2) != price.Value)
            errors["unitPrice"] = ["Informe um preço não negativo com até 16 dígitos inteiros e duas casas decimais."];
        var code = CurrencyCodes.Normalize(currency);
        if (code is null)
            errors["currency"] = ["Use uma moeda de GET /currencies."];
        if (initialQuantity < 0)
            errors["initialQuantity"] = ["O estoque inicial deve ser maior ou igual a zero."];
        return errors.Count > 0 ? Result<ProductResponse>.Failure(new ValidationError(errors))
            : Result<ProductResponse>.Success(new ProductResponse(id, name.Trim(), price!.Value, code!));
    }
}

public interface IProductStore
{
    Task<ProductResponse[]> ListAsync(CancellationToken cancellationToken);
    Task<ProductResponse?> GetAsync(Guid id, CancellationToken ct);
    Task AddAsync(ProductResponse product, CancellationToken ct);
    Task<bool> UpdateAsync(ProductResponse product, CancellationToken ct);
    Task<bool> ArchiveAsync(Guid id, CancellationToken ct);
}

public interface IProductRegistration
{
    Task CreateAsync(ProductResponse product, int initialQuantity, CancellationToken ct);
}
