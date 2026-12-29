using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Infrastructure.Persistence.Configurations;

public sealed class PetConfiguration : IEntityTypeConfiguration<Pet>
{
    public void Configure(EntityTypeBuilder<Pet> pet)
    {
        pet.Property(p => p.Name).HasMaxLength(Pet.NameMaxLength);
        pet.Property(p => p.Species).HasConversion<string>().HasMaxLength(10);
        pet.Property(p => p.Sex).HasConversion<string>().HasMaxLength(10);
        pet.Property(p => p.Breed).HasMaxLength(Pet.BreedMaxLength);
        pet.Property(p => p.Coloring).HasMaxLength(Pet.ColoringMaxLength);
        pet.Property(p => p.ChipNumber).HasMaxLength(Pet.ChipNumberMaxLength);
        pet.HasIndex(p => p.Name);
        pet.HasIndex(p => p.ChipNumber);
        pet.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Pets_Species", InList("Species", Enum.GetNames<PetSpecies>()));
            table.HasCheckConstraint("CK_Pets_Sex", InList("Sex", Enum.GetNames<PetSex>()));
        });

        // Nothing cascades: removing an owner must never remove pets.
        pet.HasOne(p => p.Owner)
            .WithMany()
            .HasForeignKey(p => p.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static string InList(string column, string[] values) =>
        $"[{column}] IN ({string.Join(", ", values.Select(v => $"N'{v}'"))})";
}
