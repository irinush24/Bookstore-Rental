namespace Capstone.Core.Model;

/// <summary>Anyone who can take books out of the shop and bring them back.</summary>
public interface IUser
{
    string UserName { get; }

    void Borrow(Book book);

    void Return(Book book);
}
