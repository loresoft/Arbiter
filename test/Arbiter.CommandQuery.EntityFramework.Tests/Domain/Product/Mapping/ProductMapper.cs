#pragma warning disable IDE0130 // Namespace does not match folder structure

using Arbiter.Mapping;

using Entities = Arbiter.CommandQuery.EntityFramework.Tests.Data.Entities;

namespace Arbiter.CommandQuery.EntityFramework.Tests.Domain.Mapping;

[GenerateMapper]
[RegisterSingleton]
internal sealed partial class ProductReadModelToProductUpdateModelMapper
    : MapperProfile<Models.ProductReadModel, Models.ProductUpdateModel>;

[GenerateMapper]
[RegisterSingleton]
internal sealed partial class ProductToProductReadModelMapper
    : MapperProfile<Entities.Product, Models.ProductReadModel>;

[GenerateMapper]
[RegisterSingleton]
internal sealed partial class ProductToProductUpdateModelMapper
    : MapperProfile<Entities.Product, Models.ProductUpdateModel>;

[GenerateMapper]
[RegisterSingleton]
internal sealed partial class ProductCreateModelToProductMapper
    : MapperProfile<Models.ProductCreateModel, Entities.Product>;

[GenerateMapper]
[RegisterSingleton]
internal sealed partial class ProductUpdateModelToProductMapper
    : MapperProfile<Models.ProductUpdateModel, Entities.Product>;
