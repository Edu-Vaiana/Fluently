using Microsoft.EntityFrameworkCore;
using TranslationManagement.Api.Models;

namespace TranslationManagement.Api
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<TranslationJob> TranslationJobs { get; set; }
        public DbSet<TranslatorModel> Translators { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TranslationJob>()
                .HasOne<TranslatorModel>()
                .WithMany()
                .HasForeignKey(job => job.AssignedTranslatorId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}