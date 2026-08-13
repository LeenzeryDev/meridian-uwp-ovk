using GalaSoft.MvvmLight.Ioc;
using GalaSoft.MvvmLight.Messaging;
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

                return users?.FirstOrDefault();
            }
            catch (OvkApiException ex) when (ex.ErrorCode == 5)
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
                    result = (response.Items, response.Count);
                }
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
                    result = (response.Items, response.Count);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "VkUserService.GetSocieties failed");
            }

            return result;
        }
    }
}
