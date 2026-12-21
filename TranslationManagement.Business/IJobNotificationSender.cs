using System.Threading;
using System.Threading.Tasks;

namespace TranslationManagement.Business;

public interface IJobNotificationSender
{
    Task SendAsync(int jobId, CancellationToken cancellationToken);
}
