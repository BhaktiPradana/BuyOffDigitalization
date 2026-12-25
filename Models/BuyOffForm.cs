using System;

namespace BuyOff.Models
{
    public class BuyOffForm
    {
        public int Id { get; set; }
        public string? Customer { get; set; }
        public string? ToolingName { get; set; }
        public string? ModelName { get; set; }
        public string? Revision { get; set; }
        public string? VendorName { get; set; }
        public string? VendorRefNo { get; set; }
        public DateTime? FabricationDate { get; set; }
        public string? ToolingType { get; set; }

        public string? Status { get; set; }
        public string? CreatedBy { get; set; }
        public string? CreatedByFullName { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string? Result_Artwork { get; set; }
        public bool Pass_Artwork { get; set; }
        public bool Fail_Artwork { get; set; }

        public string? Result_OpeningStencil { get; set; }
        public bool Pass_OpeningStencil { get; set; }
        public bool Fail_OpeningStencil { get; set; }

        public string? Result_InspCorrect { get; set; }
        public bool Pass_InspCorrect { get; set; }
        public bool Fail_InspCorrect { get; set; }

        public string? Result_FrameNotWarped { get; set; }
        public bool Pass_FrameNotWarped { get; set; }
        public bool Fail_FrameNotWarped { get; set; }

        public string? Result_MountingOrient { get; set; }
        public bool Pass_MountingOrient { get; set; }
        public bool Fail_MountingOrient { get; set; }

        public string? Result_NoDamage { get; set; }
        public bool Pass_NoDamage { get; set; }
        public bool Fail_NoDamage { get; set; }

        public string? Result_NoScratch { get; set; }
        public bool Pass_NoScratch { get; set; }
        public bool Fail_NoScratch { get; set; }

        public string? Result_NoDented { get; set; }
        public bool Pass_NoDented { get; set; }
        public bool Fail_NoDented { get; set; }
        public string? Tension_1 { get; set; }
        public bool Pass_Tension_1 { get; set; }
        public bool Fail_Tension_1 { get; set; }
        public string? Tension_2 { get; set; }
        public bool Pass_Tension_2 { get; set; }
        public bool Fail_Tension_2 { get; set; }
        public string? Tension_3 { get; set; }
        public bool Pass_Tension_3 { get; set; }
        public bool Fail_Tension_3 { get; set; }
        public string? Tension_4 { get; set; }
        public bool Pass_Tension_4 { get; set; }
        public bool Fail_Tension_4 { get; set; }
        public string? Tension_5 { get; set; }
        public bool Pass_Tension_5 { get; set; }
        public bool Fail_Tension_5 { get; set; }

        public string? StencilThickness { get; set; }
        public string? StencilQualify { get; set; }
        public string? Description { get; set; }
        public string? Remarks { get; set; }
        public string? InspectBy { get; set; }
        public DateTime? InspectDate { get; set; }
        public string? VerifiedBy { get; set; }
        public DateTime? VerifiedDate { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? ApprovedDate { get; set; }
        public DateTime? EngineerAppDate { get; set; }
        public DateTime? ManagerAppDate { get; set; }

        public string? Artwork_Photo1 { get; set; }
        public string? Artwork_Photo2 { get; set; }
        public string? Artwork_Photo3 { get; set; }
        public string? Artwork_Photo4 { get; set; }
        public string? Artwork_Photo5 { get; set; }
        public string? Artwork_Photo6 { get; set; }
        public string? Artwork_Photo7 { get; set; }
        public string? Artwork_Photo8 { get; set; }
        public string? Artwork_Photo9 { get; set; }
        public string? Artwork_Photo10 { get; set; }

        public string? OpeningStencil_Photo1 { get; set; }
        public string? OpeningStencil_Photo2 { get; set; }
        public string? OpeningStencil_Photo3 { get; set; }
        public string? OpeningStencil_Photo4 { get; set; }
        public string? OpeningStencil_Photo5 { get; set; }
        public string? OpeningStencil_Photo6 { get; set; }
        public string? OpeningStencil_Photo7 { get; set; }
        public string? OpeningStencil_Photo8 { get; set; }
        public string? OpeningStencil_Photo9 { get; set; }
        public string? OpeningStencil_Photo10 { get; set; }

        public string? InspCorrect_Photo1 { get; set; }
        public string? InspCorrect_Photo2 { get; set; }
        public string? InspCorrect_Photo3 { get; set; }
        public string? InspCorrect_Photo4 { get; set; }
        public string? InspCorrect_Photo5 { get; set; }
        public string? InspCorrect_Photo6 { get; set; }
        public string? InspCorrect_Photo7 { get; set; }
        public string? InspCorrect_Photo8 { get; set; }
        public string? InspCorrect_Photo9 { get; set; }
        public string? InspCorrect_Photo10 { get; set; }

        public string? FrameNotWarped_Photo1 { get; set; }
        public string? FrameNotWarped_Photo2 { get; set; }
        public string? FrameNotWarped_Photo3 { get; set; }
        public string? FrameNotWarped_Photo4 { get; set; }
        public string? FrameNotWarped_Photo5 { get; set; }
        public string? FrameNotWarped_Photo6 { get; set; }
        public string? FrameNotWarped_Photo7 { get; set; }
        public string? FrameNotWarped_Photo8 { get; set; }
        public string? FrameNotWarped_Photo9 { get; set; }
        public string? FrameNotWarped_Photo10 { get; set; }

        public string? MountingOrient_Photo1 { get; set; }
        public string? MountingOrient_Photo2 { get; set; }
        public string? MountingOrient_Photo3 { get; set; }
        public string? MountingOrient_Photo4 { get; set; }
        public string? MountingOrient_Photo5 { get; set; }
        public string? MountingOrient_Photo6 { get; set; }
        public string? MountingOrient_Photo7 { get; set; }
        public string? MountingOrient_Photo8 { get; set; }
        public string? MountingOrient_Photo9 { get; set; }
        public string? MountingOrient_Photo10 { get; set; }

        public string? NoDamage_Photo1 { get; set; }
        public string? NoDamage_Photo2 { get; set; }
        public string? NoDamage_Photo3 { get; set; }
        public string? NoDamage_Photo4 { get; set; }
        public string? NoDamage_Photo5 { get; set; }
        public string? NoDamage_Photo6 { get; set; }
        public string? NoDamage_Photo7 { get; set; }
        public string? NoDamage_Photo8 { get; set; }
        public string? NoDamage_Photo9 { get; set; }
        public string? NoDamage_Photo10 { get; set; }

        public string? NoScratch_Photo1 { get; set; }
        public string? NoScratch_Photo2 { get; set; }
        public string? NoScratch_Photo3 { get; set; }
        public string? NoScratch_Photo4 { get; set; }
        public string? NoScratch_Photo5 { get; set; }
        public string? NoScratch_Photo6 { get; set; }
        public string? NoScratch_Photo7 { get; set; }
        public string? NoScratch_Photo8 { get; set; }
        public string? NoScratch_Photo9 { get; set; }
        public string? NoScratch_Photo10 { get; set; }

        public string? NoDented_Photo1 { get; set; }
        public string? NoDented_Photo2 { get; set; }
        public string? NoDented_Photo3 { get; set; }
        public string? NoDented_Photo4 { get; set; }
        public string? NoDented_Photo5 { get; set; }
        public string? NoDented_Photo6 { get; set; }
        public string? NoDented_Photo7 { get; set; }
        public string? NoDented_Photo8 { get; set; }
        public string? NoDented_Photo9 { get; set; }
        public string? NoDented_Photo10 { get; set; }
    }
}
