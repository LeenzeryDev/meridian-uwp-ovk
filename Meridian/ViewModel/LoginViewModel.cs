using GalaSoft.MvvmLight.Ioc;
using GalaSoft.MvvmLight.Messaging;
using Jupiter.Mvvm;
using Meridian.Services;
using Meridian.Utils.Helpers;
using Meridian.Utils.Messaging;
using Meridian.View;
using Meridian.View.Common;
using OpenVkNetApi;
using OpenVkNetApi.Models.RequestParameters.Users;
using OpenVkNetApi.Models.Users;
using OpenVkNetApi.Utils;
using User = OpenVkNetApi.Models.Users.User;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.System;

namespace Meridian.ViewModel
{
    public class LoginViewModel : ViewModelBase
    {
        private OpenVkApi _openVkApi;

        private string _instanceUrl = OpenVkUrlHelper.NormalizeInstanceUrl(AppState.InstanceUrl);
        private string _login;
        private string _password;
        private string _twoFactorCode;
        private bool _isTwoFactorVisible;
        private bool _isLoginFormVisible;
        private bool _isLoginStartVisible = true;
        private bool _isLoginFormInputEnabled = true;
        private bool _isCaptchaVisible;
        private string _captchaImg;
        private string _captchaKey;

        private User _user;
        private string _welcomeText = Resources.GetStringByKey("Login_Start");

        public List<string> DefaultInstances { get; } = new List<string>
        {
            "https://openvk.org",
            "https://vepurovk.xyz"
        };

        public string InstanceUrl
        {
            get { return _instanceUrl; }
            set { Set(ref _instanceUrl, value); }
        }

        public string Login
        {
            get { return _login; }
            set { Set(ref _login, value); }
        }

        public string Password
        {
            get { return _password; }
            set { Set(ref _password, value); }
        }

        public string TwoFactorCode
        {
            get { return _twoFactorCode; }
            set { Set(ref _twoFactorCode, value); }
        }

        public bool IsTwoFactorVisible
        {
            get { return _isTwoFactorVisible; }
            set { Set(ref _isTwoFactorVisible, value); }
        }

        public User User
        {
            get { return _user; }
            set { Set(ref _user, value); }
        }

        public string WelcomeText
        {
            get { return _welcomeText; }
            set { Set(ref _welcomeText, value); }
        }

        public bool IsLoginFormVisible
        {
            get { return _isLoginFormVisible; }
            set { Set(ref _isLoginFormVisible, value); }
        }

        public bool IsLoginStartVisible
        {
            get { return _isLoginStartVisible; }
            set { Set(ref _isLoginStartVisible, value); }
        }

        public bool IsLoginFormInputEnabled
        {
            get { return _isLoginFormInputEnabled; }
            set { Set(ref _isLoginFormInputEnabled, value); }
        }

        public bool IsCaptchaVisible
        {
            get { return _isCaptchaVisible; }
            set { Set(ref _isCaptchaVisible, value); }
        }

        public string CaptchaImg
        {
            get { return _captchaImg; }
            set { Set(ref _captchaImg, value); }
        }

        public string CaptchaKey
        {
            get { return _captchaKey; }
            set { Set(ref _captchaKey, value); }
        }

        #region Commands

        public DelegateCommand SignInStartCommand { get; private set; }

        public DelegateCommand LoginCommand { get; private set; }

        public DelegateCommand SignUpCommand { get; private set; }

        #endregion

        public LoginViewModel()
        {
            _openVkApi = SimpleIoc.Default.GetInstance<OpenVkApi>();

            RegisterTasks("login");
        }

        protected override void InitializeCommands()
        {
            SignInStartCommand = new DelegateCommand(() =>
            {
                IsLoginFormVisible = true;
                IsLoginStartVisible = false;
                IsLoginFormInputEnabled = true;
            });

            LoginCommand = new DelegateCommand(DoLogin);

            SignUpCommand = new DelegateCommand(async () =>
            {
                var uri = OpenVkUrlHelper.NormalizeInstanceUrl(InstanceUrl);
                if (Uri.TryCreate(uri, UriKind.Absolute, out var parsedUri))
                    await Launcher.LaunchUriAsync(parsedUri);
            });
        }

        private async void DoLogin()
        {
            if (Operations["login"].IsWorking)
                return;

            var t = TaskStarted("login");

            IsLoginFormInputEnabled = false;

            try
            {
                if (!OpenVkUrlHelper.IsValidInstanceUrl(InstanceUrl))
                {
                    t.Error = Resources.GetStringByKey("Login_InvalidInstance");
                    return;
                }

                var cleanUrl = OpenVkUrlHelper.NormalizeInstanceUrl(InstanceUrl);
                InstanceUrl = cleanUrl;
                AppState.InstanceUrl = cleanUrl;

                _openVkApi = SimpleIoc.Default.GetInstance<OpenVkApi>();
                _openVkApi.SetBaseUrl(cleanUrl);

                var authResult = await _openVkApi.AuthorizeAsync(
                    Login,
                    Password,
                    clientName: "Meridian for OpenVK",
                    twoFactorCode: string.IsNullOrWhiteSpace(TwoFactorCode) ? null : TwoFactorCode.Trim());

                if (authResult != null && !string.IsNullOrEmpty(authResult.AccessToken))
                {
                    _openVkApi.SetAccessToken(authResult.AccessToken);

                    long userId = authResult.UserId;
                    if (userId == 0)
                    {
                        try
                        {
                            var profile = await _openVkApi.Account.GetProfileInfoAsync();
                            if (profile != null)
                                userId = profile.Id;
                        }
                        catch (Exception profileEx)
                        {
                            Logger.Error(profileEx, "Unable to resolve user ID from profile info");
                        }
                    }

                    AppState.Token = authResult.AccessToken;
                    AppState.UserId = userId;
                    IsTwoFactorVisible = false;
                    TwoFactorCode = null;

                    await OnLogin();
                }
                else
                {
                    t.Error = Resources.GetStringByKey("Login_CommonError");
                }
            }
            catch (OvkApiException ex) when (OpenVkUrlHelper.IsTwoFactorRequiredError(ex))
            {
                IsTwoFactorVisible = true;
                t.Error = Resources.GetStringByKey("Login_TwoFactorRequired");
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Unable to login");
                t.Error = ex.Message ?? Resources.GetStringByKey("Login_CommonError");
            }
            finally
            {
                IsLoginFormInputEnabled = true;
                t.Finish();
            }
        }

        private async Task OnLogin()
        {
            IsLoginFormVisible = false;

            try
            {
                var users = await _openVkApi.Users.GetAsync(new UsersGetParams { UserIds = AppState.UserId.ToString(), Fields = OpenVkNetApi.Models.Enums.UserFields.Photo100 });
                User = users?.FirstOrDefault();
                if (User != null)
                {
                    User.Photo100 = OpenVkUrlHelper.ResolveAbsoluteUrl(_openVkApi, User.Photo100);
                    WelcomeText = string.Format(Resources.GetStringByKey("Login_Welcome"), User.FirstName);
                }
                else
                {
                    WelcomeText = string.Format(Resources.GetStringByKey("Login_Welcome"), Login);
                }
            }
            catch
            {
                WelcomeText = string.Format(Resources.GetStringByKey("Login_Welcome"), Login);
            }

            Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = true });

            await Task.Delay(2000);

            NavigationService.Navigate(typeof(ExploreView), clearHistory: true);
        }
    }
}