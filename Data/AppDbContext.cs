using Microsoft.EntityFrameworkCore;
using SonGun.Models;

namespace SonGun.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<News> News => Set<News>();
    public DbSet<Comment> Comments => Set<Comment>();

    // Configures entity-to-table mappings, column names, and relational constraints using Fluent API
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Kategoriler");
            entity.Property(c => c.Id).HasColumnName("Id");
            entity.Property(c => c.Name).HasColumnName("KategoriAdi");
            entity.Property(c => c.Description).HasColumnName("Aciklama");
        });

        modelBuilder.Entity<News>(entity =>
        {
            entity.ToTable("Haberler");
            entity.Property(n => n.Id).HasColumnName("Id");
            entity.Property(n => n.CategoryId).HasColumnName("KategoriId");
            entity.Property(n => n.Title).HasColumnName("Baslik");
            entity.Property(n => n.Content).HasColumnName("Icerik");
            entity.Property(n => n.ImageUrl).HasColumnName("ResimUrl");
            entity.Property(n => n.Author).HasColumnName("Yazar");
            entity.Property(n => n.CreatedAt).HasColumnName("OlusturulmaTarihi");

            // Configures one-to-many relationship and restricts category deletion when articles are linked
            entity.HasOne(n => n.Category)
                .WithMany(c => c.News)
                .HasForeignKey(n => n.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Comment>(entity =>
        {
            entity.ToTable("Yorumlar");
            entity.Property(c => c.Id).HasColumnName("Id");
            entity.Property(c => c.NewsId).HasColumnName("HaberId");
            entity.Property(c => c.AuthorName).HasColumnName("YazarAdi").HasMaxLength(60).IsRequired();
            entity.Property(c => c.Content).HasColumnName("Icerik").HasMaxLength(1000).IsRequired();
            entity.Property(c => c.CreatedAt).HasColumnName("OlusturulmaTarihi");
            entity.Property(c => c.IsApproved).HasColumnName("OnaylandiMi").HasDefaultValue(false);

            // Configures one-to-many relationship and cascades deletion when parent article is deleted
            entity.HasOne(c => c.News)
                .WithMany(n => n.Comments)
                .HasForeignKey(c => c.NewsId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
