using BookingCalendarApi.Models.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Net;

namespace BookingCalendarApi.Filters
{
    public class ExceptionFilter : TypeFilterAttribute
    {
        public ExceptionFilter() : base(typeof(ExceptionFilterImpl))
        {
        }

        private class ExceptionFilterImpl : IExceptionFilter
        {
            private readonly ILogger<ExceptionFilter> _logger;

            public ExceptionFilterImpl(ILogger<ExceptionFilter> logger)
            {
                _logger = logger;
            }

            public void OnException(ExceptionContext context)
            {
                context.HttpContext.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                // Stryker disable once String : the ObjectResult formatter sets the JSON content type anyway
                context.HttpContext.Response.ContentType = "application/json";
                // Stryker disable once Boolean,Statement : MVC treats the exception as handled as soon as a Result is set
                context.ExceptionHandled = true;
                context.Result = new ObjectResult(context.Exception.Message);

                if (context.Exception is BookingCalendarException bcException)
                {
                    context.HttpContext.Response.StatusCode = (int)bcException.GetStatusCode();
                    context.Result = bcException is PoliceRecordsException police
                        ? new ObjectResult(new { police.ErrorCode, police.Message, police.Refused, police.Sent })
                        : new ObjectResult(new { bcException.ErrorCode, bcException.Message });
                }
                else
                {
                    _logger.LogError(context.Exception, "Unexpected error");
                }
            }
        }
    }
}
