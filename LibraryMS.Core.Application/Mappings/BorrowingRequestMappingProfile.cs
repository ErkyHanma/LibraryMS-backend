using AutoMapper;
using LibraryMS.Core.Application.Dtos.BorrowingRequest;
using LibraryMS.Core.Domain.Entities;

namespace LibraryMS.Core.Application.Mappings
{
    public class BorrowingRequestMappingProfile : Profile
    {
        public BorrowingRequestMappingProfile()
        {
            CreateMap<BorrowingRequest, BorrowingRequestDto>()
                .ForMember(dest => dest.Book, opt => opt.Ignore())
                .ForMember(dest => dest.User, opt => opt.Ignore())
                .ForMember(dest => dest.ReviewedBy, opt => opt.Ignore())
                .ForMember(dest => dest.PickupPass, opt => opt.Ignore());

            CreateMap<PickupPass, PickupPassDto>()
                .ForMember(dest => dest.Token, opt => opt.Ignore())
                .ForMember(dest => dest.ExpiresAt, opt => opt.Ignore());
        }
    }
}
