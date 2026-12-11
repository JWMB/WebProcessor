using ProblemSource.Models.LogItems;
using System.Text.RegularExpressions;

namespace ProblemSource.Models.Aggregates
{
    public class Phase
    {
        //public string uuid { get; set; }
        [Obsolete("Remnant from 2012")]
		public int id { get; set; }
        /// <summary>
        /// Training session counter (normally one session per weekday)
        /// </summary>
        public int training_day { get; set; }
        /// <summary>
        /// id of game/test/exercise in training plan
        /// </summary>
        public string exercise { get; set; } = string.Empty;
        /// <summary>
        /// Should be an enum - currently GUIDE (practice) or TEST (actual training)
        /// </summary>
        public string phase_type { get; set; } = string.Empty;
        /// <summary>
        /// Unix timestamp when phase started
        /// </summary>
        public long time { get; set; }
        [Obsolete]
        public int sequence { get; set; }
		/// <summary>
		/// Problems presented to the user (and their Answers) 
		/// </summary>
		public List<Problem> problems { get; set; } = new();
        [Obsolete("Aggregated data - should be removable")]
        public UserTest? user_test { get; set; }

		public string CompoundId { get; set; } = "";
		public static string UniqueIdWithinUser(Phase p) => $"{p.training_day}_{p.exercise.Replace("#", "")}_{Math.Abs(p.time)}";
		public static void SetUniqueIdWithinUser(Phase p) => p.CompoundId = UniqueIdWithinUser(p);

		public override bool Equals(object? obj)
        {
            if (obj == null || obj is Phase typed == false)
                return false;
            return training_day == typed.training_day && exercise == typed.exercise && phase_type == typed.phase_type && time == typed.time && problems.Count() == typed.problems.Count();
        }

        public override int GetHashCode() => $"{id} {training_day} {exercise} {time}".GetHashCode();

        public static Phase Create(NewPhaseLogItem newPhase) //, string userId)
        {
            return new Phase
            {
                //uuid = userId,
                time = newPhase.time,
                phase_type = newPhase.phase_type,
                exercise = newPhase.exercise,
                training_day = newPhase.training_day,
                sequence = newPhase.sequence,
            };
        }

        public static Phase CreateUnknown(long time, int trainingDay)
        {
            return new Phase
            {
                exercise = "undef",
                time = time,
                phase_type = "undef",
                training_day = trainingDay,
            };
        }

        public static string GetExerciseCommonName(string exercise) => Regex.Replace(exercise, @"#\d+", ""); // TODO: #intro as well?

		public static Phase CreateForTest(int suffix)
        {
            return new Phase
            {
                exercise = $"a{suffix}",
                phase_type = "a",
                training_day = 1,
                sequence = 1,
                time = 1,
                user_test = new UserTest
                {
                },
                problems = 
                    Enumerable.Range(0, 10).Select(pi => new Problem
                    {
                        answers = Enumerable.Range(0, 10).Select(ai =>
                            new Answer
                            {
                                answer = "a",
                                correct = true,
                                response_time = 1,
                                time = 1,
                                tries = 1
                            }
                        ).ToList()
                    }).ToList(),
            };
        }
    }
}
