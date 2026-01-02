using System;
using System.Collections.Generic;
using System.Text;

namespace WL.Authentication.Services.Interface
{
    public interface IRabbitMQService
    {
        void PublishEmailVerification(string email, string code, string firstName);
        void PublishSmsVerification(string phoneNumber, string code);
    }
}
