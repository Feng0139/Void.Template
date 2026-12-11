using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;

namespace Void.Core.Services.Security;

public interface IMenuService
{
    Task<IReadOnlyList<MenuDto>> GetListAsync(
        GetMenuListQuery query, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MenuTreeNodeDto>> GetTreeAsync(
        GetMenuTreeQuery query, CancellationToken cancellationToken = default);

    Task<MenuDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<MenuDto> CreateAsync(CreateMenuCommand command, CancellationToken cancellationToken = default);

    Task<MenuDto> UpdateAsync(UpdateMenuCommand command, CancellationToken cancellationToken = default);

    Task DeleteCascadeAsync(DeleteMenuCascadeCommand command, CancellationToken cancellationToken = default);
}

public sealed class MenuService(
    IRepository<Menu> menuRepository,
    IRepository<PermissionMenu> permissionMenuRepository,
    IStringLocalizer<ErrorMessages> localizer)
    : IMenuService, IScopedDependency
{
    public async Task<IReadOnlyList<MenuDto>> GetListAsync(
        GetMenuListQuery query, CancellationToken cancellationToken = default)
    {
        var dbQuery = menuRepository.QueryNoTracking();
        if (query.Status.HasValue)
            dbQuery = dbQuery.Where(item => item.Status == query.Status.Value);

        var items = await dbQuery
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return items.Select(ToDto).ToArray();
    }

    public async Task<IReadOnlyList<MenuTreeNodeDto>> GetTreeAsync(
        GetMenuTreeQuery query, CancellationToken cancellationToken = default)
    {
        var all = await GetListAsync(new GetMenuListQuery(query.Status), cancellationToken);

        return BuildTree(all, Guid.Empty);
    }

    public async Task<MenuDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await menuRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("RBAC_MENU_NOT_FOUND"), "RBAC_MENU_NOT_FOUND");

        return ToDto(entity);
    }

    public async Task<MenuDto> CreateAsync(CreateMenuCommand command, CancellationToken cancellationToken = default)
    {
        if (command.ParentId != Guid.Empty
            && !await menuRepository.AnyAsync(item => item.Id == command.ParentId, cancellationToken))
        {
            throw new NotFoundException(localizer.GetError("RBAC_MENU_PARENT_NOT_FOUND"), "RBAC_MENU_PARENT_NOT_FOUND");
        }

        var entity = new Menu
        {
            Id = Guid.NewGuid(),
            ParentId = command.ParentId,
            Type = command.Type,
            Name = command.Name.Trim(),
            Description = command.Description.Trim(),
            Path = command.Path.Trim(),
            Icon = command.Icon.Trim(),
            Sequence = command.Sequence,
            Status = command.Status
        };

        await menuRepository.InsertAsync(entity, cancellationToken);

        return ToDto(entity);
    }

    public async Task<MenuDto> UpdateAsync(UpdateMenuCommand command, CancellationToken cancellationToken = default)
    {
        var entity = await menuRepository
            .Query()
            .SingleOrDefaultAsync(item => item.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("RBAC_MENU_NOT_FOUND"), "RBAC_MENU_NOT_FOUND");

        if (command.ParentId != Guid.Empty)
        {
            if (command.ParentId == command.Id)
                throw new ConflictException(localizer.GetError("RBAC_HIERARCHY_CYCLE"), "RBAC_HIERARCHY_CYCLE");

            var all = await menuRepository
                .QueryNoTracking()
                .Select(item => new { item.Id, item.ParentId })
                .ToListAsync(cancellationToken);

            if (all.All(item => item.Id != command.ParentId))
                throw new NotFoundException(localizer.GetError("RBAC_MENU_PARENT_NOT_FOUND"), "RBAC_MENU_PARENT_NOT_FOUND");

            var descendants = RoleService.CollectDescendants(command.Id, all.Select(item => (item.Id, item.ParentId)));
            if (descendants.Contains(command.ParentId))
                throw new ConflictException(localizer.GetError("RBAC_HIERARCHY_CYCLE"), "RBAC_HIERARCHY_CYCLE");
        }

        entity.ParentId = command.ParentId;
        entity.Type = command.Type;
        entity.Name = command.Name.Trim();
        entity.Description = command.Description.Trim();
        entity.Path = command.Path.Trim();
        entity.Icon = command.Icon.Trim();
        entity.Sequence = command.Sequence;
        entity.Status = command.Status;

        return ToDto(entity);
    }

    public async Task DeleteCascadeAsync(DeleteMenuCascadeCommand command, CancellationToken cancellationToken = default)
    {
        var all = await menuRepository.Query().ToListAsync(cancellationToken);
        var root = all.SingleOrDefault(item => item.Id == command.Id)
            ?? throw new NotFoundException(localizer.GetError("RBAC_MENU_NOT_FOUND"), "RBAC_MENU_NOT_FOUND");

        var toDeleteIds = RoleService.CollectDescendants(root.Id, all.Select(item => (item.Id, item.ParentId)));
        toDeleteIds.Add(root.Id);

        var permissionMenus = await permissionMenuRepository
            .Query()
            .Where(item => toDeleteIds.Contains(item.MenuId))
            .ToListAsync(cancellationToken);
        if (permissionMenus.Count > 0)
            await permissionMenuRepository.DeleteManyAsync(permissionMenus, cancellationToken);

        var menusToDelete = all.Where(item => toDeleteIds.Contains(item.Id)).ToList();
        await menuRepository.DeleteManyAsync(menusToDelete, cancellationToken);
    }

    internal static MenuDto ToDto(Menu entity)
    {
        return new MenuDto(
            entity.Id,
            entity.ParentId,
            entity.Type,
            entity.Name,
            entity.Description,
            entity.Path,
            entity.Icon,
            entity.Sequence,
            entity.Status,
            entity.CreatedAt);
    }

    private static IReadOnlyList<MenuTreeNodeDto> BuildTree(IReadOnlyList<MenuDto> all, Guid parentId)
    {
        return all
            .Where(item => item.ParentId == parentId)
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .Select(item => new MenuTreeNodeDto(
                item.Id,
                item.ParentId,
                item.Type,
                item.Name,
                item.Description,
                item.Path,
                item.Icon,
                item.Sequence,
                item.Status,
                item.CreatedAt,
                BuildTree(all, item.Id)))
            .ToArray();
    }
}
