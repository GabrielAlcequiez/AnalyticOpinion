namespace AnalyticOpinion.Data.Interfaces;

// Carga FactOpinion de OpinionAnalytics a partir de StageOpinion.
public interface IFactLoader
{
    Task LoadAsync(CancellationToken cancellationToken);
}
