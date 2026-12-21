using System.ComponentModel.DataAnnotations;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TranslationManagement.Api.Models;

namespace TranslationManagement.Api.Controlers
{
    [ApiController]
    [Route("api/TranslatorsManagement/[action]")]
    public class TranslatorManagementController : ControllerBase
    {
        private readonly ILogger<TranslatorManagementController> _logger;
        private AppDbContext _context;

        public TranslatorManagementController(IServiceScopeFactory scopeFactory, ILogger<TranslatorManagementController> logger)
        {
            _context = scopeFactory.CreateScope().ServiceProvider.GetService<AppDbContext>();
            _logger = logger;
        }

        [HttpGet]
        public TranslatorResponse[] GetTranslators()
        {
            return ToResponses(_context.Translators);
        }

        [HttpGet]
        public TranslatorResponse[] GetTranslatorsByName(string name)
        {
            return ToResponses(_context.Translators.Where(t => t.Name == name));
        }

        private static TranslatorResponse[] ToResponses(IQueryable<TranslatorModel> translators)
        {
            return translators
                .Select(t => new TranslatorResponse(t.Id, t.Name, t.HourlyRate, t.Status))
                .ToArray();
        }

        [HttpPost]
        public bool AddTranslator(TranslatorModel translator)
        {
            _context.Translators.Add(translator);
            return _context.SaveChanges() > 0;
        }
        
        [HttpPost]
        public IActionResult UpdateTranslatorStatus([FromQuery] UpdateTranslatorStatusRequest request)
        {
            var newStatus = request.NewStatus.Value;
            _logger.LogInformation("User status update request: " + newStatus + " for user " + request.Translator.ToString());
            var job = _context.Translators.SingleOrDefault(j => j.Id == request.Translator);
            if (job is null)
            {
                return Problem(title: "Translator not found", statusCode: StatusCodes.Status404NotFound);
            }

            job.Status = newStatus.ToString();
            _context.SaveChanges();

            return NoContent();
        }
    }

    public class UpdateTranslatorStatusRequest
    {
        public int Translator { get; set; }

        [Required]
        [EnumDataType(typeof(TranslatorStatus))]
        public TranslatorStatus? NewStatus { get; set; }
    }
}