using GalaSoft.MvvmLight.Ioc;
using GalaSoft.MvvmLight.Messaging;
using Meridian.Utils.Helpers;
using Meridian.Utils.Messaging;
using OpenVkNetApi;
using OpenVkNetApi.Utils;
using OpenVkNetApi.Models.Enums;
using OpenVkNetApi.Models.Groups;
using OpenVkNetApi.Models.RequestParameters.Friends;
using OpenVkNetApi.Models.RequestParameters.Groups;
using OpenVkNetApi.Models.RequestParameters.Users;
using OpenVkNetApi.Models.Users;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Meridian.Services.VK
{
    public class VkUserService
    {
        private OpenVkApi _openVkApi => SimpleIoc.Default.GetInstance<OpenVkApi>();

        public VkUserService()
        {
        }

        public async Task<User> GetUser(long userId = 0)
        {
            try
            {
                var id = userId != 0 ? userId : AppState.UserId;
                var users = await _openVkApi.Users.GetAsync(new UsersGetParams
                {
                    UserIds = id.ToString(),
                    Fields = UserFields.Photo100 | UserFields.Photo400Orig | UserFields.Photo50 | UserFields.Photo200
                });

                var user = users?.FirstOrDefault();
                NormalizeUserPhotos(user);
                return user;
            }
            catch (OvkApiException ex) when (OpenVkUrlHelper.IsInvalidTokenError(ex))
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkUserService.GetUser failed");
            }

            return null;
        }

        public async Task<(List<User> Friends, int TotalCount)> GetFriends(int count = 0, int offset = 0, long userId = 0)
        {
            (List<User> Friends, int TotalCount) result = (null, 0);

            try
            {
                var targetId = userId != 0 ? userId : AppState.UserId;
                var response = await _openVkApi.Friends.GetAsync(new FriendsGetParams
                {
                    UserId = (int)targetId,
                    Count = count > 0 ? count : 100,
                    Offset = offset,
                    Fields = UserFields.Photo100 | UserFields.Photo400Orig | UserFields.Photo50 | UserFields.Photo200
                });

                if (response != null && response.Items != null)
                {
                    foreach (var friend in response.Items)
                        NormalizeUserPhotos(friend);

                    result = (response.Items, response.Count);
                }
            }
            catch (OvkApiException ex) when (OpenVkUrlHelper.IsInvalidTokenError(ex))
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkUserService.GetFriends failed");
            }

            return result;
        }

        public async Task<(List<Group> Societies, int TotalCount)> GetSocieties(int count = 0, int offset = 0, long userId = 0)
        {
            (List<Group> Societies, int TotalCount) result = (null, 0);

            try
            {
                var targetId = userId != 0 ? userId : AppState.UserId;
                var response = await _openVkApi.Groups.GetAsync(new GroupsGetParams
                {
                    UserId = (int)targetId,
                    Count = count > 0 ? count : 100,
                    Offset = offset,
                    Extended = true,
                    Fields = GroupFields.Photo100 | GroupFields.Photo200
                });

                if (response != null && response.Items != null)
                {
                    foreach (var group in response.Items)
                        NormalizeGroupPhotos(group);

                    result = (response.Items, response.Count);
                }
            }
            catch (OvkApiException ex) when (OpenVkUrlHelper.IsInvalidTokenError(ex))
            {
                Messenger.Default.Send(new MessageUserAuthChanged { IsLoggedIn = false });
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkUserService.GetSocieties failed");
            }

            return result;
        }

        private void NormalizeUserPhotos(User user)
        {
            if (user == null)
                return;

            user.Photo50 = OpenVkUrlHelper.ResolveAbsoluteUrl(_openVkApi, user.Photo50);
            user.Photo100 = OpenVkUrlHelper.ResolveAbsoluteUrl(_openVkApi, user.Photo100);
            user.Photo200 = OpenVkUrlHelper.ResolveAbsoluteUrl(_openVkApi, user.Photo200);
            user.Photo400Orig = OpenVkUrlHelper.ResolveAbsoluteUrl(_openVkApi, user.Photo400Orig);
        }

        private void NormalizeGroupPhotos(Group group)
        {
            if (group == null)
                return;

            group.Photo50 = OpenVkUrlHelper.ResolveAbsoluteUrl(_openVkApi, group.Photo50);
            group.Photo100 = OpenVkUrlHelper.ResolveAbsoluteUrl(_openVkApi, group.Photo100);
            group.Photo200 = OpenVkUrlHelper.ResolveAbsoluteUrl(_openVkApi, group.Photo200);
        }
    }
}
