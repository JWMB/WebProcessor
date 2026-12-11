namespace ProblemSource.Models
{
    public class SyncResult
    {
		/// <summary>
		/// Strange pattern - should be a regular HTTP error with potential details like https://www.rfc-editor.org/rfc/rfc9457.html
		/// </summary>
		public string? error { get; set; }
        [Obsolete()]
        public string? warning { get; set; }
        public string sessionToken { get; set; } = Guid.NewGuid().ToString();
        /// <summary>
        /// The user state <see cref="UserFullState"/>. For some reason, client expects this to be a JSON string, not a JSON object
        /// </summary>
        public string state { get; set; } = "";

        public string messages { get; set; } = "";
        public bool phasesInsertFail { get; set; }
    }
}
