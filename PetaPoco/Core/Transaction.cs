namespace PetaPoco
{
    /// <summary>
    /// A scoped Transaction object to facilitate maintaining transaction depth counts and proper rollbacks.
    /// </summary>
    public class Transaction : ITransaction
    {
        private IDatabase _db;

        /// <summary>
        /// Creates a new Transaction instance for the specified database, and begins the transaction.
        /// </summary>
        /// <param name="database">The database instance that will execute the transaction.</param>
        /// <seealso cref="IDatabase.BeginTransaction"/>
        public Transaction(IDatabase database)
        {
            _db = database;
            _db.BeginTransaction();
        }

        /// <inheritdoc/>
        public void Complete()
        {
            // Completion consumes this scope even when the provider rejects the commit.
            var db = _db;
            _db = null;
            db.CompleteTransaction();
        }


        /// <summary>
        /// Closes the transaction scope, rolling back the transaction if not completed by a call to <see cref="Complete"/>.
        /// </summary>
        /// <seealso cref="IDatabase.AbortTransaction"/>
        public void Dispose()
        {
            var db = _db;
            _db = null;
            db?.AbortTransaction();
        }
    }
}
