using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using TranslationManagement.Api.DemoData;
using TranslationManagement.Api.JobFiles;
using TranslationManagement.Api.Notifications;
using TranslationManagement.Api.Services;
using TranslationManagement.Business;
using TranslationManagement.DAL;

namespace TranslationManagement.Api
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        public void ConfigureServices(IServiceCollection services)
        {
            services.AddControllers();
            services.AddJobNotifications();
            services.AddTransient<IJobFileReader, TxtJobFileReader>();
            services.AddTransient<IJobFileReader, XmlJobFileReader>();
            services.AddTransient<JobFileImporter>();
            services.AddScoped<TranslationJobService>();
            services.AddScoped<DemoDataSeeder>();
            services.AddScoped<JobTranslatorAssignmentService>();
            services.AddScoped<IJobStore, JobStore>();
            services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo { Title = "TranslationManagement.Api", Version = "v1" });
            });

            services.AddDbContext<AppDbContext>(options => 
                options.UseSqlite("Data Source=TranslationAppDatabase.db"));
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            app.UseSwagger();
            app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "TranslationManagement.Api v1"));

            app.UseRouting();
            app.UseAuthorization();
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
            });
        }
    }
}
