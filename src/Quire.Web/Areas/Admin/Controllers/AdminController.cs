using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Quire.Web.Controllers;
using Quire.Web.Models;

namespace Quire.Web.Areas.Admin.Controllers;

/// <summary>
/// Every admin controller inherits from this class, so the role check cannot be forgotten on a new page.
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
public abstract class AdminController : StoreController;
