using ProblemSource.Models.LogItems;

namespace ProblemSource.Models.Aggregates
{
    public class Answer
    {
		[Obsolete("Remnant from 2012")]
		public int id { get; set; }
		[Obsolete("Remnant from 2012")]
		public int problem_id { get; set; }
		/// <summary>
		/// Unix timestamp - when user finished responding
		/// </summary>
		public long time { get; set; }
        /// <summary>
        /// Was the response correct
        /// </summary>
        public bool correct { get; set; }
		/// <summary>
		/// milliseconds from when user could start responding until finished
		/// </summary>
	    public int response_time { get; set; }
        /// <summary>
        /// Rendition of the response (varies by stimuli type)
        /// </summary>
        public string answer { get; set; } = string.Empty;
        /// <summary>
        /// Used at the discretion of the logic server
        /// </summary>
        public int tries { get; set; }

        public static Answer Create(AnswerLogItem answer)
        {
            return new Answer
            {
                answer = answer.answer,
                correct = answer.correct,
                response_time = answer.response_time,
                time = answer.time,
                tries = answer.tries
            };
        }
    }
}
