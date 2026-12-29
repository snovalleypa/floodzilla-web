using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Data.SqlClient;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using FloodzillaWeb.Cache;
using FloodzillaWeb.Models;
using FloodzillaWeb.Models.FzModels;
using FloodzillaWeb.Services;
using FloodzillaWeb.ViewModels.Account;
using FzCommon;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace FloodzillaWeb.Controllers
{
    [Authorize]
    public class AccountController(
        FloodzillaContext context,
        IMemoryCache memoryCache,
        UserPermissions userPermissions,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager) : FloodzillaController(context, memoryCache, userPermissions, userManager)
    {
        private readonly SignInManager<ApplicationUser> _signInManager = signInManager;

        //
        // GET: /Account/NotAuthorized
        [HttpGet]
        [AllowAnonymous]
        public IActionResult NotAuthorized(string returnUrl = "/Admin")
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        //
        // GET: /Account/Login
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string returnUrl = "/Admin")
        {
            ViewData["ReturnUrl"] = returnUrl;
            ViewBag.GoogleCaptchaSiteKey = FzConfig.Config[FzConfig.Keys.GoogleCaptchaSiteKey];
            return View();
        }

        // ADMIN TOOL ONLY
        // POST: /Account/Login
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            ViewBag.GoogleCaptchaSiteKey = FzConfig.Config[FzConfig.Keys.GoogleCaptchaSiteKey];
            if (ModelState.IsValid)
            {
                GoogleReCaptcha grc = GoogleReCaptcha.GetResponse(FzConfig.Config[FzConfig.Keys.GoogleCaptchaSecretKey], Request.Form[GoogleReCaptcha.USER_RESPONSE_FORM_FIELD]);
                if (grc == null) return View("Error");
                if (!grc.Success)
                {
                    TempData["error"] = "Captcha not verified. Please try again.";
                    await AuthenticationLog.LogAuthenticationEvent("AdminLogin:CaptchaNotVerified", "CaptchaFailure", RemoteAddress(), model.Email);
                    return View(model);
                }

                // This doesn't count login failures towards account lockout
                // To enable password failures to trigger account lockout, set lockoutOnFailure: true
                var result = await _signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: false);
                if (result.Succeeded)
                {
                    await AuthenticationLog.LogAuthenticationEvent("AdminLogin:Success", "Success", RemoteAddress(), model.Email);
                    return Redirect(returnUrl);
                }
                if (result.RequiresTwoFactor)
                {
                    //$ TODO: Two Factor auth?
                    //$                    return RedirectToAction(nameof(SendCode), new { ReturnUrl = returnUrl, RememberMe = model.RememberMe });
                }
                if (result.IsLockedOut)
                {
                    await AuthenticationLog.LogAuthenticationEvent("AdminLogin:Failure", "LockedOut", RemoteAddress(), model.Email);
                    return View("Lockout");
                }
                else
                {
                    await AuthenticationLog.LogAuthenticationEvent("AdminLogin:Failure", "Failure", RemoteAddress(), model.Email);
                    ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                    return View(model);
                }
            }

            // If we got this far, something failed, redisplay form
            return View(model);
        }

        [AllowAnonymous]
        public IActionResult Guest()
        {
            ViewBag.GoogleCaptchaSiteKey = FzConfig.Config[FzConfig.Keys.GoogleCaptchaSiteKey];
            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Guest(GuestRegisterViewModel vm)
        {
            if (ModelState.IsValid)
            {
                GoogleReCaptcha grc = GoogleReCaptcha.GetResponse(FzConfig.Config[FzConfig.Keys.GoogleCaptchaSecretKey], Request.Form[GoogleReCaptcha.USER_RESPONSE_FORM_FIELD]);
                if (grc == null) return View("Error");
                if (!grc.Success)
                {
                    TempData["error"] = "Captcha not verified. Please try again.";
                    ViewBag.GoogleCaptchaSiteKey = FzConfig.Config[FzConfig.Keys.GoogleCaptchaSiteKey];
                    await AuthenticationLog.LogAuthenticationEvent("AdminCreateAccount:CaptchaNotVerified", "CaptchaFailure", RemoteAddress(), vm.Email);
                    return View(vm);
                }

                CreateUserResult cur = await this.CreateUserAsync(vm.Email, vm.Password, vm.FirstName, vm.LastName, null, false);
                if (cur.Succeeded)
                {
                    await AuthenticationLog.LogAuthenticationEvent("AdminCreateAccount:Success", "Success", RemoteAddress(), vm.Email, cur.NewUser.Id);
                    return View("GuestAccountSuccess");
                }
                else
                {
                    await AuthenticationLog.LogAuthenticationEvent("AdminCreateAccount:Failure", "Failure", RemoteAddress(), vm.Email);
                    ModelState.AddModelError(string.Empty, "An error occurred when creating this user.");
                }

            }
            ViewBag.GoogleCaptchaSiteKey = FzConfig.Config[FzConfig.Keys.GoogleCaptchaSiteKey];
            return View(vm);
        }

        //
        // POST: /Account/LogOff
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LogOff()
        {
            await AuthenticationLog.LogAuthenticationEvent("AdminLogOff:Success", "Success", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
            await _signInManager.SignOutAsync();
            return Redirect("/Admin");
        }

        //
        // GET: /Account/Logout
        [HttpGet]
        public async Task<IActionResult> Logout()
        {
            await AuthenticationLog.LogAuthenticationEvent("AdminLogout:Success", "Success", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
            await _signInManager.SignOutAsync();
            return Redirect("/Admin");
        }

        //
        // GET: /Account/ForgotPassword
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword()
        {
            ViewBag.GoogleCaptchaSiteKey = FzConfig.Config[FzConfig.Keys.GoogleCaptchaSiteKey];
            return View();
        }

        //
        // POST: /Account/ForgotPassword
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (ModelState.IsValid)
            {
                GoogleReCaptcha grc = GoogleReCaptcha.GetResponse(FzConfig.Config[FzConfig.Keys.GoogleCaptchaSecretKey], Request.Form[GoogleReCaptcha.USER_RESPONSE_FORM_FIELD]);
                if (grc == null) return View("Error");
                if (!grc.Success)
                {
                    TempData["error"] = "Captcha not verified. Please try again.";
                    ViewBag.GoogleCaptchaSiteKey = FzConfig.Config[FzConfig.Keys.GoogleCaptchaSiteKey];
                    await AuthenticationLog.LogAuthenticationEvent("ForgotPassword:CaptchaNotVerified", "CaptchaFailure", RemoteAddress(), model.Email);
                    return View(model);
                }

                var user = await _userManager.FindByNameAsync(model.Email);
                if (user == null)
                {
                    // Don't reveal that the user does not exist or is not confirmed
                    await AuthenticationLog.LogAuthenticationEvent("ForgotPassword:InvalidEmail", "InvalidEmail", RemoteAddress(), model.Email);
                    return View("ForgotPasswordConfirmation");
                }

                var code = await _userManager.GeneratePasswordResetTokenAsync(user);
                var callbackUrl = Url.Action("ResetPassword", "Account", new { userId = user.Id, code = code }, protocol: HttpContext.Request.Scheme);
                Users userinfo = (from u in _context.Users where u.AspNetUserId == user.Id select u).FirstOrDefault();

                ResetPasswordEmailModel rpm = new ResetPasswordEmailModel()
                {
                    FirstName = userinfo.FirstName,
                    LastName = userinfo.LastName,
                    CallbackUrl = callbackUrl,
                };
                using SqlConnection sqlcn = new SqlConnection(FzConfig.Config[FzConfig.Keys.SqlConnectionString]);
                await sqlcn.OpenAsync();
                NotificationManager nm = new();
                await nm.SendEmailModelToRecipientList(sqlcn,
                                                       rpm,
                                                       FzConfig.Config[FzConfig.Keys.EmailFromAddress],
                                                       model.Email);
                await AuthenticationLog.LogAuthenticationEvent("ForgotPassword:EmailSent", "EmailSent", RemoteAddress(), model.Email);
                return View("ForgotPasswordConfirmation");
            }

            // If we got this far, something failed, redisplay form
            return View(model);
        }

        //
        // GET: /Account/ForgotPasswordConfirmation
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPasswordConfirmation()
        {
            return View();
        }

        //
        // GET: /Account/ResetPassword
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPassword(string code = null)
        {
            return code == null ? View("Error") : View();
        }

        //
        // POST: /Account/ResetPassword
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }
            var user = await _userManager.FindByNameAsync(model.Email);
            if (user == null)
            {
                // Don't reveal that the user does not exist
                await AuthenticationLog.LogAuthenticationEvent("ResetPassword:InvalidEmail", "InvalidEmail", RemoteAddress(), model.Email);
                return RedirectToAction(nameof(AccountController.ResetPasswordConfirmation), "Account");
            }
            var result = await _userManager.ResetPasswordAsync(user, model.Code, model.Password);
            if (result.Succeeded)
            {
                await AuthenticationLog.LogAuthenticationEvent("ResetPassword:Success", "Success", RemoteAddress(), model.Email);
                return RedirectToAction(nameof(AccountController.ResetPasswordConfirmation), "Account");
            }
            await AuthenticationLog.LogAuthenticationEvent("ResetPassword:Failure", "Failure", RemoteAddress(), model.Email);
            AddErrors(result);
            return View();
        }

        //
        // GET: /Account/ResetPasswordConfirmation
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPasswordConfirmation()
        {
            return View();
        }

        //
        // GET: /Account/SendCode
        [HttpGet]
        [AllowAnonymous]
        public async Task<ActionResult> SendCode(string returnUrl = null, bool rememberMe = false)
        {
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                return View("Error");
            }
            var userFactors = await _userManager.GetValidTwoFactorProvidersAsync(user);
            var factorOptions = userFactors.Select(purpose => new SelectListItem { Text = purpose, Value = purpose }).ToList();
            return View(new SendCodeViewModel { Providers = factorOptions, ReturnUrl = returnUrl, RememberMe = rememberMe });
        }

        //
        // GET: /Account/VerifyCode
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> VerifyCode(string provider, bool rememberMe, string returnUrl = null)
        {
            // Require that the user has already logged in via username/password or external login
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                return View("Error");
            }
            return View(new VerifyCodeViewModel { Provider = provider, ReturnUrl = returnUrl, RememberMe = rememberMe });
        }

        //
        // POST: /Account/VerifyCode
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyCode(VerifyCodeViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // The following code protects for brute force attacks against the two factor codes.
            // If a user enters incorrect codes for a specified amount of time then the user account
            // will be locked out for a specified amount of time.
            var result = await _signInManager.TwoFactorSignInAsync(model.Provider, model.Code, model.RememberMe, model.RememberBrowser);
            if (result.Succeeded)
            {
                return Redirect(model.ReturnUrl);
            }
            if (result.IsLockedOut)
            {
                //$ TODO: How should we notify about this kind of thing?
                return View("Lockout");
            }
            else
            {
                ModelState.AddModelError(string.Empty, "Invalid code.");
                return View(model);
            }
        }

        private void AddErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }

        public class AuthenticateModel
        {
            public string Username { get; set; }
            public string Password { get; set; }
            public bool RememberMe { get; set; }
            public string CaptchaToken { get; set; }
        }
        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> Authenticate([FromBody] AuthenticateModel model)
        {
            try
            {
                //$ hack to allow development of mobile version while we work on figuring out captcha
                if (model.CaptchaToken != "mobile login")
                {
                    GoogleReCaptcha grc = GoogleReCaptcha.GetResponse(FzConfig.Config[FzConfig.Keys.GoogleInvisibleCaptchaSecretKey], model.CaptchaToken);
                    if (grc == null || !grc.Success)
                    {
                        await AuthenticationLog.LogAuthenticationEvent("Authenticate:CaptchaNotVerified", "CaptchaFailure", RemoteAddress(), model.Username);
                        return Unauthorized("Captcha not verified. Please try again.");
                    }
                }
                ApplicationUser? user = await _userManager.FindByNameAsync(model.Username);
                if (user == null)
                {
                    await AuthenticationLog.LogAuthenticationEvent("Authenticate:Failure", "BadUsername", RemoteAddress(), model.Username);
                    return Unauthorized("The username or password was incorrect.");
                }
                var result = await _signInManager.CheckPasswordSignInAsync(user, model.Password, false);
                if (!result.Succeeded)
                {
                    await AuthenticationLog.LogAuthenticationEvent("Authenticate:Failure", "BadPassword", RemoteAddress(), model.Username);
                    return Unauthorized("The username or password was incorrect.");
                }

                SessionAuthInfo sai = await JwtManager.CreateSessionAuthInfo(_userManager, _context, user, model.RememberMe, null);
                await AuthenticationLog.LogAuthenticationEvent("Authenticate:Success", "Success", RemoteAddress(), model.Username, user.Id);
                return Ok(sai);
            }
            catch
            {
                //$ TODO: Log this exception somewhere?
                return BadRequest("An error occurred while processing this request.");
            }
        }

        public class CreateAccountModel
        {
            public string FirstName { get; set; }
            public string LastName { get; set; }
            public string Username { get; set; }
            public string Password { get; set; }
            public string Phone { get; set; }
            public bool RememberMe { get; set; }
            public string CaptchaToken { get; set; }
        }

        public class UpdateAccountModel
        {
            public string FirstName { get; set; }
            public string LastName { get; set; }
            public string Email { get; set; }
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> CreateAccount([FromBody] CreateAccountModel model)
        {
            try
            {
                //$ hack to allow development of mobile version while we work on figuring out captcha
                if (model.CaptchaToken != "mobile login")
                {
                    GoogleReCaptcha grc = GoogleReCaptcha.GetResponse(FzConfig.Config[FzConfig.Keys.GoogleInvisibleCaptchaSecretKey], model.CaptchaToken);
                    if (grc == null || !grc.Success)
                    {
                        await AuthenticationLog.LogAuthenticationEvent("CreateAccount:CaptchaNotVerified", "CaptchaFailure", RemoteAddress(), model.Username);
                        return Unauthorized("Captcha not verified. Please try again.");
                    }
                }

                CreateUserResult cur = await this.CreateUserAsync(model.Username, model.Password, model.FirstName, model.LastName, model.Phone, false);
                if (!cur.Succeeded)
                {
                    if (cur.UserExists)
                    {
                        await AuthenticationLog.LogAuthenticationEvent("CreateAccount:UserExists", "UserExists", RemoteAddress(), model.Username);
                        return Conflict();
                    }
                }

                SessionAuthInfo sai = await JwtManager.CreateSessionAuthInfo(_userManager, _context, cur.NewUser, model.RememberMe, null);
                await AuthenticationLog.LogAuthenticationEvent("CreateAccount:Success", "Success", RemoteAddress(), model.Username);
                return Ok(sai);
            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("CreateAccount:Exception", "Exception", RemoteAddress(), model.Username, null, e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        public class ForgotPasswordModel
        {
            public string Email { get; set; }
            public string CaptchaToken { get; set; }
        }

        //$ TODO: Rename this once we remove all the old account-management code...
        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> APIForgotPassword([FromBody] ForgotPasswordModel model)
        {
            try
            {
                //$ hack to allow development of mobile version while we work on figuring out captcha
                if (model.CaptchaToken != "mobile login")
                {
                    GoogleReCaptcha grc = GoogleReCaptcha.GetResponse(FzConfig.Config[FzConfig.Keys.GoogleInvisibleCaptchaSecretKey], model.CaptchaToken);
                    if (grc == null || !grc.Success)
                    {
                        await AuthenticationLog.LogAuthenticationEvent("APIForgotPassword:CaptchaNotVerified", "CaptchaFailure", RemoteAddress(), model.Email);
                        return Unauthorized("Captcha not verified. Please try again.");
                    }
                }

                var user = await _userManager.FindByNameAsync(model.Email);
                if (user == null)
                {
                    // Don't reveal that the user does not exist or is not confirmed
                    await AuthenticationLog.LogAuthenticationEvent("APIForgotPassword:InvalidEmail", "InvalidEmail", RemoteAddress(), model.Email);
                    return Ok(new { success = true });
                }

                var code = await _userManager.GeneratePasswordResetTokenAsync(user);

                //$ TODO: This assumes that the API and the website are running at
                //$ the same server/port/scheme.  If that changes, then we'll need
                //$ to put a target server/port/scheme into config...
                string callbackUrl = String.Format("{0}://{1}/user/resetpassword?userId={2}&code={3}",
                                                   Request.Scheme, Request.Host, user.Id, Uri.EscapeDataString(code));
                Users userinfo = (from u in _context.Users where u.AspNetUserId == user.Id select u).FirstOrDefault();

                ResetPasswordEmailModel rpm = new ResetPasswordEmailModel()
                {
                    FirstName = userinfo.FirstName,
                    LastName = userinfo.LastName,
                    CallbackUrl = callbackUrl,
                };
                using SqlConnection sqlcn = new SqlConnection(FzConfig.Config[FzConfig.Keys.SqlConnectionString]);
                await sqlcn.OpenAsync();
                NotificationManager nm = new();
                await nm.SendEmailModelToRecipientList(sqlcn,
                                                       rpm,
                                                       FzConfig.Config[FzConfig.Keys.EmailFromAddress],
                                                       model.Email);
                await AuthenticationLog.LogAuthenticationEvent("APIForgotPassword:EmailSent", "EmailSent", RemoteAddress(), model.Email);
                return Ok(new { success = true });
            }
            catch
            {
                //$ TODO: Log this exception somewhere?
                return BadRequest("An error occurred while processing this request.");
            }
        }

        public class SetPasswordModel
        {
            // These two are only used for Reset mode
            public string UserId { get; set; }
            public string Code { get; set; }

            // This is only used for Set mode
            public string OldPassword { get; set; }

            public string NewPassword { get; set; }
        }

        //$ TODO: Rename this once we remove all the old account-management code...
        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> APISetPassword([FromBody] SetPasswordModel model)
        {
            try
            {
                ApplicationUser user = await SecurityHelper.GetApplicationUser(User, _userManager);
                if (user != null)
                {
                    var result = await _userManager.ChangePasswordAsync(user, model.OldPassword, model.NewPassword);
                    if (result.Succeeded)
                    {
                        await AuthenticationLog.LogAuthenticationEvent("APISetPassword:Success", "Success", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                        return Ok(new { Success = true });
                    }
                    else if (result.Errors.Any(e => e.Code == "PasswordMismatch"))
                    {
                        await AuthenticationLog.LogAuthenticationEvent("APISetPassword:Failure", "BadPassword", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                        return Unauthorized("The username or password was incorrect.");
                    }
                }
                await AuthenticationLog.LogAuthenticationEvent("APISetPassword:Failure", "Error", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                return BadRequest("An error occurred while processing this request.");
            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("APISetPassword:Failure", "Exception", RemoteAddress(), GetUserEmail(), GetAspNetUserId(), e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        //$ TODO: Rename this once we remove all the old account-management code...
        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> APICreatePassword([FromBody] SetPasswordModel model)
        {
            try
            {
                ApplicationUser user = await SecurityHelper.GetApplicationUser(User, _userManager);
                if (user != null)
                {
                    var result = await _userManager.AddPasswordAsync(user, model.NewPassword);
                    if (result.Succeeded)
                    {
                        //$ TODO: RememberMe?
                        await AuthenticationLog.LogAuthenticationEvent("APICreatePassword:Success", "Success", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                        SessionAuthInfo sai = await JwtManager.CreateSessionAuthInfo(_userManager, _context, user, false, null);
                        return Ok(sai);
                    }
                    else if (result.Errors.Any(e => e.Code == "UserAlreadyHasPassword"))
                    {
                        await AuthenticationLog.LogAuthenticationEvent("APICreatePassword:Failure", "UserAlreadyHasPassword", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                        return Conflict();
                    }
                }
                await AuthenticationLog.LogAuthenticationEvent("APICreatePassword:Failure", "Error", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                return BadRequest("An error occurred while processing this request.");
            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("APICreatePassword:Failure", "Exception", RemoteAddress(), GetUserEmail(), GetAspNetUserId(), e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        //$ TODO: Rename this once we remove all the old account-management code...
        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> APIResetPassword([FromBody] SetPasswordModel model)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(model.UserId);
                if (user != null)
                {
                    var result = await _userManager.ResetPasswordAsync(user, model.Code, model.NewPassword);
                    if (result.Succeeded)
                    {
                        await AuthenticationLog.LogAuthenticationEvent("APIResetPassword:Success", "Success", RemoteAddress(), user.Email, user.Id);
                        return Ok(new { Success = true });
                    }
                    else
                    {
                        // Look for some specific conditions to return specific errors for.
                        if (result.Errors.Any(e => e.Code == "InvalidToken"))
                        {
                            await AuthenticationLog.LogAuthenticationEvent("APIResetPassword:Failure", "BadToken", RemoteAddress(), user.Email, user.Id);
                            return Unauthorized("The token was invalid.");
                        }
                    }
                }
                await AuthenticationLog.LogAuthenticationEvent("APIResetPassword:Failure", "Error", RemoteAddress(), user?.Email, user?.Id);
                return BadRequest("An error occurred while processing this request.");
            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("APIResetPassword:Failure", "Error", RemoteAddress(), null, model.UserId, e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> FullyDeleteUser()
        {
            try
            {
                ApplicationUser aspUser = await SecurityHelper.GetApplicationUser(User, _userManager);
                if (aspUser != null)
                {
                    await _signInManager.SignOutAsync();

                    using SqlConnection sqlcn = new SqlConnection(FzConfig.Config[FzConfig.Keys.SqlConnectionString]);
                    await sqlcn.OpenAsync();
                    UserBase user = await UserBase.GetUserForAspNetUserAsync(sqlcn, aspUser.Id);
                    await SlackClient.SendFullUserDeletionRequest(aspUser.Email, user.Id, aspUser.Id);
                    await UserBase.FullyDeleteUser(sqlcn, user.Id, aspUser.Id);

                    await AuthenticationLog.LogAuthenticationEvent("FullyDeleteUser:Success", "Success", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                    return Ok(new { success = true });
                }
                await AuthenticationLog.LogAuthenticationEvent("FullyDeleteUser:Failure", "InvalidUser", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                return BadRequest("An error occurred while processing this request.");
            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("FullyDeleteUser:Failure", "Exception", RemoteAddress(), GetUserEmail(), GetAspNetUserId(), e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        public class SetDevicePushTokenModel
        {
            public string? DeviceId { get; set; }
            public string? Language { get; set; }
            public string Token { get; set; }
            public string Platform { get; set; }
        }

        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> SetDevicePushToken([FromBody] SetDevicePushTokenModel model)
        {
            if (model == null)
            {
                return BadRequest("One or more parameters is invalid.");
            }
            if (String.IsNullOrWhiteSpace(model.Token))
            {
                return BadRequest("Token is required.");
            }
            try
            {
                ApplicationUser aspUser = await SecurityHelper.GetApplicationUser(User, _userManager);
                if (aspUser != null)
                {
                    using SqlConnection sqlcn = new SqlConnection(FzConfig.Config[FzConfig.Keys.SqlConnectionString]);
                    await sqlcn.OpenAsync();
                    UserBase user = await UserBase.GetUserForAspNetUserAsync(sqlcn, aspUser.Id);
                    try
                    {
                        await PushDeviceLog.Create(sqlcn,
                                                   DateTime.Now,
                                                   Environment.MachineName,
                                                   PushDeviceLog.EntryType_Registered,
                                                   model.Token,
                                                   user.Id,
                                                   model.Platform,
                                                   model.Language,
                                                   "Registered via API");
                    }
                    catch
                    {
                        // We can just eat this -- if we don't log it, we'll survive...
                    }
                    await UserDevicePushToken.EnsureToken(sqlcn, user.Id, model.Token, model.Platform, DateTime.UtcNow, model.Language, model.DeviceId);
                    return Ok();
                }
                else
                {
                    return BadRequest("An error occurred while processing this request.");
                }
            }
            catch
            {
                //$ TODO: Log this exception somewhere?
                return BadRequest("An error occurred while processing this request.");
            }
        }

        [HttpGet]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> SendVerificationEmail()
        {
            try
            {
                ApplicationUser user = await SecurityHelper.GetApplicationUser(User, _userManager);
                if (user != null)
                {
                    var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);

                    //$ TODO: This assumes that the API and the website are running at
                    //$ the same server/port/scheme.  If that changes, then we'll need
                    //$ to put a target server/port/scheme into config...
                    string callbackUrl = String.Format("{0}://{1}/user/verifyemail?userId={2}&token={3}",
                                                       Request.Scheme, Request.Host, user.Id, Uri.EscapeDataString(token));
                    Users userinfo = (from u in _context.Users where u.AspNetUserId == user.Id select u).FirstOrDefault();
                    VerifyEmailEmailModel vem = new VerifyEmailEmailModel()
                    {
                        FirstName = userinfo.FirstName,
                        LastName = userinfo.LastName,
                        CallbackUrl = callbackUrl,
                    };

                    using SqlConnection sqlcn = new SqlConnection(FzConfig.Config[FzConfig.Keys.SqlConnectionString]);
                    await sqlcn.OpenAsync();
                    NotificationManager nm = new();
                    await nm.SendEmailModelToRecipientList(sqlcn,
                                                           vem,
                                                           FzConfig.Config[FzConfig.Keys.EmailFromAddress],
                                                           user.UserName);
                    await AuthenticationLog.LogAuthenticationEvent("SendVerificationEmail:Success", "Success", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                    return Ok(new { success = true });
                }
                await AuthenticationLog.LogAuthenticationEvent("SendVerificationEmail:Failure", "Error", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                return BadRequest("An error occurred while processing this request.");
            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("SendVerificationEmail:Failure", "Exception", RemoteAddress(), GetUserEmail(), GetAspNetUserId(), e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> VerifyEmail([FromBody] string token)
        {
            try
            {
                ApplicationUser user = await SecurityHelper.GetApplicationUser(User, _userManager);
                if (user != null)
                {
                    IdentityResult res = await _userManager.ConfirmEmailAsync(user, token);
                    if (res.Succeeded)
                    {
                        await AuthenticationLog.LogAuthenticationEvent("VerifyEmail:Success", "Success", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                        return Ok(new { success = true });
                    }
                    else
                    {
                        await AuthenticationLog.LogAuthenticationEvent("VerifyEmail:Failure", "NotValidated", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                        return BadRequest(res.Errors.First().Description);
                    }
                }
                await AuthenticationLog.LogAuthenticationEvent("VerifyEmail:Failure", "Error", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                return BadRequest("An error occurred while processing this request.");
            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("VerifyEmail:Failure", "Exception", RemoteAddress(), GetUserEmail(), GetAspNetUserId(), e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> SendPhoneVerificationSms([FromBody] string phone)
        {
            try
            {
                ApplicationUser user = await SecurityHelper.GetApplicationUser(User, _userManager);
                if (user != null)
                {
                    using SqlConnection sqlcn = new SqlConnection(FzConfig.Config[FzConfig.Keys.SqlConnectionString]);
                    await sqlcn.OpenAsync();
                    string token = await _userManager.GenerateChangePhoneNumberTokenAsync(user, phone);

                    Users userinfo = (from u in _context.Users where u.AspNetUserId == user.Id select u).FirstOrDefault();
                    VerifyPhoneSmsEmailModel vpsm = new VerifyPhoneSmsEmailModel()
                    {
                        Code = token,
                    };
                    SmsClient client = new SmsClient();
                    SmsSendResult result = await client.SendSms(sqlcn, userinfo, phone, user.UserName, vpsm);
                    await sqlcn.CloseAsync();
                    switch (result)
                    {
                        case SmsSendResult.Success:
                            await AuthenticationLog.LogAuthenticationEvent("SendPhoneVerificationSms:Success", "Success", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                            return Ok(new { success = true });
                        case SmsSendResult.InvalidNumber:
                            await AuthenticationLog.LogAuthenticationEvent("SendPhoneVerificationSms:Failure", "InvalidPhone", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                            return BadRequest("Invalid Phone Number.");
                        case SmsSendResult.Failure:
                        case SmsSendResult.NotSending:
                            await AuthenticationLog.LogAuthenticationEvent("SendPhoneVerificationSms:Failure", "Error", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                            return StatusCode(500, "An error occurred while processing this request.");
                    }
                }
                await AuthenticationLog.LogAuthenticationEvent("SendPhoneVerificationSms:Failure", "Error", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                return StatusCode(500, "An error occurred while processing this request.");
            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("SendPhoneVerificationSms:Failure", "Exception", RemoteAddress(), GetUserEmail(), GetAspNetUserId(), e.ToString());
                return StatusCode(500, "An error occurred while processing this request.");
            }
        }

        public class VerifyPhoneModel
        {
            public string Phone { get; set; }
            public string Code { get; set; }
        }

        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> VerifyPhone([FromBody] VerifyPhoneModel model)
        {
            try
            {
                ApplicationUser user = await SecurityHelper.GetApplicationUser(User, _userManager);
                if (user != null)
                {
                    IdentityResult res = await _userManager.ChangePhoneNumberAsync(user, model.Phone, model.Code);
                    if (res.Succeeded)
                    {
                        await AuthenticationLog.LogAuthenticationEvent("VerifyPhone:Success", "Success", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                        return Ok(new { success = true });
                    }
                    else
                    {
                        await AuthenticationLog.LogAuthenticationEvent("VerifyPhone:Failure", res.Errors.First().Description, RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                        return BadRequest(res.Errors.First().Description);
                    }
                }
                await AuthenticationLog.LogAuthenticationEvent("VerifyPhone:Failure", "Error", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                return BadRequest("An error occurred while processing this request.");
            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("VerifyPhone:Failure", "Exception", RemoteAddress(), GetUserEmail(), GetAspNetUserId(), e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        [HttpGet]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> Reauthenticate()
        {
            try
            {
                ApplicationUser user = await SecurityHelper.GetApplicationUser(User, _userManager);
                if (user != null)
                {
                    bool rememberMe = JwtManager.GetRememberMeClaim(User.Claims);
                    string loginProvider = JwtManager.GetLoginProviderClaim(User.Claims);
                    SessionAuthInfo sai = await JwtManager.CreateSessionAuthInfo(_userManager, _context, user, rememberMe, loginProvider);
                    await AuthenticationLog.LogAuthenticationEvent("Reauthenticate:Success", "Success", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                    return Ok(sai);
                }
                await AuthenticationLog.LogAuthenticationEvent("Reauthenticate:Failure", "Error", RemoteAddress(), GetUserEmail(), GetAspNetUserId());
                return BadRequest("An error occurred while processing this request.");
            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("Reauthenticate:Failure", "Error", RemoteAddress(), GetUserEmail(), GetAspNetUserId(), e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        [HttpPost]
        [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
        public async Task<IActionResult> UpdateAccount([FromBody] UpdateAccountModel model)
        {
            try
            {
                ApplicationUser user = await SecurityHelper.GetApplicationUser(User, _userManager);
                if (user != null)
                {
                    Users userinfo = (from u in _context.Users where u.AspNetUserId == user.Id select u).FirstOrDefault();
                    if (!String.IsNullOrEmpty(model.FirstName) && !String.IsNullOrEmpty(model.LastName))
                    {
                        userinfo.FirstName = model.FirstName;
                        userinfo.LastName = model.LastName;
                        await _context.SaveChangesAsync();
                    }

                    if (!String.IsNullOrEmpty(model.Email) && (model.Email != user.UserName))
                    {
                        var result = await _userManager.SetUserNameAsync(user, model.Email);
                        if (!result.Succeeded)
                        {
                            if (result.Errors.Any(e => e.Code == "DuplicateUserName"))
                            {
                                return Conflict();
                            }
                            return BadRequest("An error occurred while processing this request.");
                        }
                        result = await _userManager.SetEmailAsync(user, model.Email);
                        if (!result.Succeeded)
                        {
                            if (result.Errors.Any(e => e.Code == "DuplicateUserName"))
                            {
                                return Conflict();
                            }
                            return BadRequest("An error occurred while processing this request.");
                        }
                    }

                    bool rememberMe = JwtManager.GetRememberMeClaim(User.Claims);
                    SessionAuthInfo sai = await JwtManager.CreateSessionAuthInfo(_userManager, _context, user, rememberMe, null);
                    return Ok(sai);
                }
                return BadRequest("An error occurred while processing this request.");
            }
            catch
            {
                //$ TODO: Log this exception somewhere?
                return BadRequest("An error occurred while processing this request.");
            }
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> AuthenticateWithGoogle([FromBody] string idToken)
        {
            try
            {
                OpenIdConnectConfiguration config = await FloodzillaWeb.Startup.GoogleAuthProvider.GetConfigurationAsync();
                return await DoOAuthAuthentication(Constants.GoogleLoginProviderName,
                                                   idToken,
                                                   null,
                                                   null, 
                                                   JwtRegisteredClaimNames.GivenName, 
                                                   JwtRegisteredClaimNames.FamilyName, 
                                                   config);

            }
            catch (Exception e)
            {
                await AuthenticationLog.LogAuthenticationEvent("AuthenticateWithGoogle:Failure", "Exception", RemoteAddress(), null, null, e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        public class AuthenticateWithAppleModel
        {
            public string? FirstName { get; set; }
            public string? LastName { get; set; }
            public string? IdToken { get; set; }
        }
        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> AuthenticateWithApple([FromBody] AuthenticateWithAppleModel model)
        {
            try
            {
                if (model.IdToken == null)
                {
                    await AuthenticationLog.LogAuthenticationEvent("AuthenticateWithApple:Failure", "MissingToken", RemoteAddress());
                    return BadRequest("An error occurred while processing this request.");
                }

                // Apple authentication doesn't give the client firstname/lastname on any login attempts after
                // the first.  Generally this is probably fine for us, because we only want this info on the
                // first login, when we create the Floodzilla user for the Apple user.  However, we should
                // have fallbacks just in case...
                string? firstName = model.FirstName;
                if (String.IsNullOrWhiteSpace(firstName))
                {
                    firstName = "Apple";
                }
                string? lastName = model.LastName;
                if (String.IsNullOrWhiteSpace(lastName))
                {
                    lastName = "User";
                }

                OpenIdConnectConfiguration config = await FloodzillaWeb.Startup.AppleAuthProvider.GetConfigurationAsync();
                return await DoOAuthAuthentication(Constants.AppleLoginProviderName, model.IdToken, firstName, lastName, null, null, config);
            }
            catch (Exception e)
            {
                ErrorManager.ReportException(ErrorSeverity.Major, "AuthenticateWithApple", e);

                await AuthenticationLog.LogAuthenticationEvent("AuthenticateWithApple:Failure", "Error", RemoteAddress(), null, null, e.ToString());
                return BadRequest("An error occurred while processing this request.");
            }
        }

        [NonAction]
        private async Task<IActionResult> DoOAuthAuthentication(string providerName,
                                                                string token,
                                                                string? providedFirstName,
                                                                string? providedLastName,
                                                                string? firstNameClaim,
                                                                string? lastNameClaim,
                                                                OpenIdConnectConfiguration config)
        {
            string authLogFailureTag = "DoOAuthAuthentication-" + providerName + ":Failure";
            string authLogSuccessTag = "DoOAuthAuthentication-" + providerName + ":Success";
            ClaimsPrincipal? claims = await JwtManager.ValidateOidcToken(token, config);
            if (claims == null)
            {
                // This shouldn't really happen; ValidateOidcToken should throw...
                await AuthenticationLog.LogAuthenticationEvent(authLogFailureTag, "TokenError", RemoteAddress());
                return BadRequest("An error occurred while processing this request.");
            }
            string? firstName = providedFirstName;
            string? lastName = providedLastName;
            if (firstNameClaim != null)
            {
                firstName = GetJwtClaim(claims, firstNameClaim);
            }
            if (lastNameClaim != null)
            {
                lastName = GetJwtClaim(claims, lastNameClaim);
            }

            // Provide fallbacks just in case...
            if (firstName == null)
            {
                firstName = "Anonymous";
            }
            if (lastName == null)
            {
                lastName = "User";
            }

            string? email = GetJwtClaim(claims, JwtRegisteredClaimNames.Email);
            string? providerUserId = GetJwtClaim(claims, JwtRegisteredClaimNames.Sub);
            string? emailVerifiedClaim = GetJwtClaim(claims, JwtRegisteredClaimNames.EmailVerified);
            bool emailVerified = (emailVerifiedClaim ?? "false").Equals("true", StringComparison.InvariantCultureIgnoreCase);

            if (!String.IsNullOrEmpty(email) && !String.IsNullOrEmpty(providerUserId))
            {
                ApplicationUser? user = await _userManager.FindByLoginAsync(providerName, providerUserId);
                if (user == null)
                {
                    CreateUserResult cur = await this.CreateUserAsync(email, null, firstName, lastName, null, emailVerified);
                    if (cur.Succeeded)
                    {
                        user = cur.NewUser;

                        // Associate the new user with the Apple userid.
                        UserLoginInfo uli = new(providerName,
                                                providerUserId,
                                                email);
                        await _userManager.AddLoginAsync(user, uli);
                        await AuthenticationLog.LogAuthenticationEvent(authLogSuccessTag, "CreatedAccount", RemoteAddress(), email, user.Id);
                    }
                }
                if (user != null)
                {
                    if (emailVerified && !string.IsNullOrEmpty(email))
                    {
                        // The email address has been updated -- we should update our records to match.
                        if (!email.Equals(user.Email, StringComparison.InvariantCultureIgnoreCase))
                        {
                            var result = await _userManager.SetEmailAsync(user, email);
                            if (result.Succeeded)
                            {
                                var confToken = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                                var confirmResult = await _userManager.ConfirmEmailAsync(user, confToken);
                                await _userManager.SetUserNameAsync(user, email);
                            }
                            await AuthenticationLog.LogAuthenticationEvent(authLogSuccessTag, "UpdatedEmail", RemoteAddress(), email, user.Id);
                        }
                    }
                    SessionAuthInfo sai = await JwtManager.CreateSessionAuthInfo(_userManager, _context, user, true, providerName);
                    await AuthenticationLog.LogAuthenticationEvent(authLogSuccessTag, "LoggedIn", RemoteAddress(), email, user.Id);
                    return Ok(sai);
                }
            }
            await AuthenticationLog.LogAuthenticationEvent(authLogFailureTag, "Error", RemoteAddress(), email);
            return BadRequest("An error occurred while processing this request.");
        }

        private static string? GetJwtClaim(JwtSecurityToken jwt, string claimType)
        {
            Claim? c = jwt.Claims.FirstOrDefault(c => c.Type == claimType);
            if (c == null)
            {
                return null;
            }
            return c.Value;
        }

        private static string? GetJwtClaim(ClaimsPrincipal claims, string claimType)
        {
            Claim? c = claims.Claims.FirstOrDefault(c => c.Type == claimType);
            if (c == null)
            {
                return null;
            }
            return c.Value;
        }

        //$ TODO: Model errors may need to be set here to handle user-exists, etc?
        internal class CreateUserResult
        {
            internal bool Succeeded { get; set; }
            internal bool UserExists { get; set; }
            internal ApplicationUser NewUser { get; set; }
        }

        private async Task<CreateUserResult> CreateUserAsync(string email,
                                                             string? password,
                                                             string firstName,
                                                             string lastName,
                                                             string? phone,
                                                             bool confirmEmail)
        {
            var user = new ApplicationUser() { Email = email, UserName = email, PhoneNumber = phone, EmailConfirmed = confirmEmail };
            IdentityResult createUserResult;
            if (String.IsNullOrEmpty(password))
            {
                createUserResult = await _userManager.CreateAsync(user);
            }
            else
            {
                createUserResult = await _userManager.CreateAsync(user, password);
            }

            if (createUserResult.Succeeded)
            {
                var roleAssign = await _userManager.AddToRoleAsync(user, "Guest");
                if (roleAssign.Succeeded)
                {
                    Users uinfo = new Users();
                    uinfo.FirstName = firstName;
                    uinfo.LastName = lastName;
                    uinfo.AspNetUserId = user.Id;
                    uinfo.NotifyViaEmail = true;
                    uinfo.CreatedOn = DateTime.UtcNow;

                    _context.Users.Add(uinfo);
                    int res = _context.SaveChanges();
                    if (res > 0)
                    {
                        _applicationCache.RemoveCache(CacheOptions.Users);
                    }

                    return new CreateUserResult()
                    {
                        Succeeded = true,
                        NewUser = user,
                    };
                }
            }
            return new CreateUserResult()
            {
                Succeeded = false,
                UserExists = createUserResult.Errors.Any(e => e.Code == "DuplicateUserName"),
            };
        }
    }
}
