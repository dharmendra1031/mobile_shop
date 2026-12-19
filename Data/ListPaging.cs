using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Garage_spare_parts.Data;
public static class ListPaging
{
    public const int PageSize=10;
    public static async Task<int> PrepareAsync<T>(Controller controller,IQueryable<T> query,int page,CancellationToken ct)
    {
        var count=await query.CountAsync(ct);
        var last=Math.Max(1,(int)(((long)count+PageSize-1)/PageSize));
        page=Math.Clamp(page,1,last);
        controller.ViewData["ListPage"]=page;
        controller.ViewData["ListPages"]=last;
        controller.ViewData["ListCount"]=count;
        return page;
    }
}
