using CsvHelper;
using Microsoft.Extensions.FileProviders;
using MongoDB.Driver;
using ProblemSource.Models.Aggregates;
using ProblemSourceModule.Models;
using ProblemSourceModule.Services.Storage;
using System.IO.Compression;
using System.Text.RegularExpressions;
using TrainingApi.Services;

namespace TrainingApi.Background
{
	public class ExportFullTrialsProcessor : BackgroundProcessorBase
	{
		public class Config : ProcessorConfigBase
		{
			public required string ExportFilePath { get; set; }
			public List<int>? TrainingIdFilter { get; set; }
		}

		private readonly Config config;
		private readonly IMongoDatabase database;
		private readonly IFileProvider fileProvider;

		public ExportFullTrialsProcessor(Config config, IMongoDatabase database, IFileProvider fileProvider)
			: base(config)
		{
			this.config = config;
			this.database = database;
			this.fileProvider = fileProvider;
		}

		protected override async Task<BackgroundProcessorResult> ProcessInner()
		{
			try
			{
				var rowCount = await Export(config);
				return new BackgroundProcessorResult(true, Notes: $"{rowCount} rows exported to {config.ExportFilePath}");
			}
			catch (Exception ex)
			{
				return new BackgroundProcessorResult(false, Error: ex.Message);
			}
		}

		public async Task<int> Export(Config config)
		{
			var file = fileProvider.GetFileInfo(config.ExportFilePath);
			if (file.PhysicalPath == null)
				throw new Exception($"No physical path available for '{config.ExportFilePath}'");

			var rows = await GetExportRows(new User { Email = "system", Role = Roles.SuperAdmin, Trainings = new() }, config.TrainingIdFilter, database);
			if (!rows.Any())
				throw new Exception($"No data to export {(config.TrainingIdFilter != null ? string.Join(",", config.TrainingIdFilter) : "")}");

			if (file.Name.ToLower().EndsWith(".zip"))
				await WriteZip(rows, file.PhysicalPath);
			else
				await WriteTsv(rows, file.PhysicalPath);

			return rows.Count();
		}

		public static async Task<User?> FindOwningUser(IEnumerable<int> trainingIds, IUserRepository userRepository)
		{
			// Find first teacher who has any of the ids and use their email as filename
			var allUsers = await userRepository.GetAll();
			return allUsers.FirstOrDefault(o => o.Trainings.GetAllIds().Intersect(trainingIds).Any());
		}

		public static async Task<IEnumerable<TrialDataExportRow>> GetExportRows(User user, IEnumerable<int>? trainingIds, IMongoDatabase database, long? maxRows = null, TimeSpan? pauseBetweenChunks = null)
		{
			var userForFilename = user;

			var globalPermission = user.Role == Roles.Admin || user.Role == Roles.SuperAdmin;
			if (trainingIds?.Any() == true)
			{
				if (!globalPermission)
				{
					var intersect = user.Trainings.GetAllIds().Intersect(trainingIds);
					if (intersect.Count() < trainingIds.Count())
						throw new ArgumentException("Trainings not owned!");
					trainingIds = intersect.ToList();
				}
			}
			else if (!globalPermission)
				trainingIds = user.Trainings.GetAllIds().ToList();


			var trainingsRepo = new ProblemSourceModule.Services.Storage.MongoDb.MongoTrainingRepository(database);
			var trainings = (trainingIds == null ? await trainingsRepo.GetAll() : await trainingsRepo.GetByIds(trainingIds))
				.GroupBy(o => o.Id)
				.ToDictionary(o => o.Key, o => o.First());


			var collection = database.GetCollection<ProblemSourceModule.Services.Storage.MongoDb.MongoTrainingAssociatedDocumentWrapper<Phase>>("Phase");

			var all = trainingIds == null ? await collection.FindAsync(o => true) : await collection.FindAsync(o => trainingIds.Contains(o.TrainingId));
			// TODO: always filter by training.Consent == true
			var cnt = 0L;
			var byTrainingDayAndPhase = new Dictionary<int, Dictionary<int, Dictionary<string, Phase>>>();
			while (await all.MoveNextAsync())
			{
				if (maxRows.HasValue && cnt > maxRows.Value)
					break;

				var rows = all.Current.ToList();
				foreach (var row in rows)
				{
					if (!byTrainingDayAndPhase.TryGetValue(row.TrainingId, out var byDay))
					{
						byDay = new();
						byTrainingDayAndPhase[row.TrainingId] = byDay;
					}
					if (!byDay.TryGetValue(row.Document.training_day, out var byPhase))
					{
						byPhase = new();
						byDay[row.Document.training_day] = byPhase;
					}
					var phaseId = Phase.UniqueIdWithinUser(row.Document);

					if (maxRows.HasValue && cnt++ > maxRows.Value)
						break;

					if (!byPhase.TryGetValue(phaseId, out var existing))
						byPhase[phaseId] = row.Document;
					else if (row.Document.problems.Count >= existing.problems.Count && row.Document.problems.LastOrDefault()?.answers.Count > existing.problems.LastOrDefault()?.answers.Count)
						byPhase[phaseId] = row.Document;
					else
						Console.WriteLine($"lesser {row.TrainingId} {phaseId}");
				}

				if (pauseBetweenChunks != null)
				{
					await Task.Delay(pauseBetweenChunks.Value);
				}
			}


			var rxOnlyLetters = new Regex(@"^[a-zA-Z.+]+$");
			var rxWWM = new Regex(@"WordWithMedia \{ ([^}]+)\}");
			var exportRows = byTrainingDayAndPhase.SelectMany(trainingKV =>
			{
				var training = trainings.GetValueOrDefault(trainingKV.Key);
				return trainingKV.Value.SelectMany(dayKV =>
					dayKV.Value.SelectMany(phase =>
					{
						var probs = phase.Value.problems.OrderBy(o => o.time).ToList();
						return probs.Select((pb, i) =>
						{
							return new TrialDataExportRow(
								trainingKV.Key,
								training?.Username ?? "N/A",
								training?.Gender ?? "N/A",
								training?.BirthDate?.ToString() ?? "N/A",
								dayKV.Key,
								phase.Value.exercise,
								pb.answers.LastOrDefault()?.correct == true,
								pb.time, // phase.Value.time,
								rxOnlyLetters.IsMatch(pb.problem_string) ? "" : rxWWM.Replace(pb.problem_string, m => $"{m.Groups[1]}"),
								Math.Round(pb.level, 3), training?.TrainingPlanName ?? "",
								(int)((pb.answers.LastOrDefault()?.time ?? pb.time) - pb.time),
								pb.answers.Count);
						});
					})
					);
			}).ToList();

			return exportRows;
		}

		public static async Task WriteTsv(IEnumerable<TrialDataExportRow> rows, string filename)
		{
			TablularDataHelpers.WriteFile(rows, filename);
		}
		public static async Task WriteZip(IEnumerable<TrialDataExportRow> rows, string filename)
		{
			//var str = TablularDataHelpers.WriteToString(exportRows);
			//return File(System.Text.Encoding.UTF8.GetBytes(str), "text/csv", filename);

			using var memoryStream = new MemoryStream();
			using var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true);

			var demoFile = archive.CreateEntry("file.tsv", CompressionLevel.Optimal);
			using var entryStream = demoFile.Open();
			
			{
				using var innerStream = new MemoryStream();
				using var writer = new StreamWriter(innerStream);
				using var csvWriter = CsvWriter.Create(writer, TablularDataHelpers.DefaultConfig);
				TablularDataHelpers.Write(rows, csvWriter);
				await writer.FlushAsync();
				await innerStream.FlushAsync();
				innerStream.Seek(0, SeekOrigin.Begin);
				innerStream.CopyTo(entryStream);
			}

			//using var streamWriter = new StreamWriter(entryStream);
			//TablularDataHelpers.Write(rows, entryStream);
			//contentStream.CopyTo(entryStream);
			//streamWriter.Write("Bar!");
			//await entryStream.FlushAsync();
			//await entryStream.DisposeAsync();

			using var fileStream = new FileStream(filename, FileMode.Create);
			memoryStream.Seek(0, SeekOrigin.Begin);
			memoryStream.CopyTo(fileStream);

			//memoryStream.Seek(0, SeekOrigin.Begin);
			//return File(memoryStream.ToArray(), "application/zip", filename);
		}

		public record TrialDataExportRow(
			int account_id,
			string username,
			string gender,
			string birth,
			int training_day,
			string exercise,
			bool correct,
			long problem_time,
			string problem_string,
			decimal level,
			string training_plan_name,
			//long targetTime,
			int response_time,
			int tries
			// bool is_intro
			// numberline_mod
			// weight_mod
			// age_lower
			// predicted_level
			// predicted_tier
		);
	}


}