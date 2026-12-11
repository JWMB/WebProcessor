using ProblemSource.Models.LogItems;

namespace ProblemSource.Models.Aggregates
{
    public class Problem
    {
        [Obsolete("Remnant from 2012")]
        public int id { get; set; }
		[Obsolete("Remnant from 2012")]
		public int phase_id { get; set; }
        /// <summary>
        /// Difficulty level of the problem
        /// </summary>
        public decimal level { get; set; }

        /// <summary>
        /// Unix timestamp - when presented to user
        /// </summary>
        public long time { get; set; }
        /// <summary>
        /// Stimulus type, for helping parsing the <see cref="problem_string"/>
        /// </summary>
        public string problem_type { get; set; } = string.Empty;
        /// <summary>
        /// Compact rendition of the parameters of the stimulus
        /// </summary>
        public string problem_string { get; set; } = string.Empty;

        /// <summary>
        /// User might have done several attempts at responding to the same stimulus
        /// </summary>
        public List<Answer> answers { get; set; } = new();

        public static Problem Create(NewProblemLogItem newProblem)
        {
            return new Problem
            {
                level = newProblem.level,
                problem_string = newProblem.problem_string,
                problem_type = newProblem.problem_type,
                time = newProblem.time,
            };
        }

        public static Problem CreateUnknown(long time)
        {
            return new Problem
            {
                level = 0,
                problem_string = "N/A",
                problem_type = "N/A",
                time = time,
            };
        }
    }
}
