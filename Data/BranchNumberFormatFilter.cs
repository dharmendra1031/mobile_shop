using System.Globalization;
using Microsoft.AspNetCore.Mvc.Filters;
namespace Garage_spare_parts.Data;

// Change grouping only; decimal separators, precision and accounting values remain unchanged.
public sealed class BranchNumberFormatFilter(AccessControl access):IAsyncResourceFilter
{
 public async Task OnResourceExecutionAsync(ResourceExecutingContext context,ResourceExecutionDelegate next)
 {
  var original=CultureInfo.CurrentCulture;
  if(context.HttpContext.User.Identity?.IsAuthenticated==true && await access.CurrentBranchAsync()!=null && !access.GroupDigits)
  {
   var display=(CultureInfo)original.Clone();
   display.NumberFormat.NumberGroupSizes=[0];
   CultureInfo.CurrentCulture=display;
  }
  try { await next(); }
  finally { CultureInfo.CurrentCulture=original; }
 }
}
