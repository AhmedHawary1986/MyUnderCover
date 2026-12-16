using Microsoft.EntityFrameworkCore;

namespace UnderCover.Backend.Data;

public class UnderCoverDbContext(DbContextOptions<UnderCoverDbContext> options) : DbContext(options)
{
}
