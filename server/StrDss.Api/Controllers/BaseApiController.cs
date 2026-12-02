using Microsoft.AspNetCore.Mvc;
using StrDss.Common;
using StrDss.Model;

namespace StrDss.Api.Controllers
{
    [ApiController]
    public class BaseApiController : ControllerBase
    {
        protected ICurrentUser _currentUser;
        protected IConfiguration _config;
        protected ILogger<StrDssLogger> _logger;

        public BaseApiController(ICurrentUser currentUser, IConfiguration config, ILogger<StrDssLogger> logger)
        {
            _currentUser = currentUser;
            _config = config;
            _logger = logger;
        }
    }
}
