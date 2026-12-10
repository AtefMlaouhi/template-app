using Egma.Template.Application.Features.Items.Models;

namespace Egma.Template.Application.Abstractions.Repositories;

public interface IItemReadRepository
{
    Task<IReadOnlyList<ItemModel>> GetAllAsync(CancellationToken cancellationToken);
}
