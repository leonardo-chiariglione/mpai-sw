using Mpai.Core;

namespace Mpai.Aif.Tests;

// THE NAME OF A SUBJECT OF THE GALLERY (2026-12-12): "Leonardo." and "Leonardo" were two subjects, so that the face matched one and the voice the other and the person was
// refused ("not eligible"). The spaces and the punctuation around a name are not part of it; the punctuation inside it is (Anne-Marie, O'Neil).
public class SubjectNamesTests
{
    [Theory]
    [InlineData("Leonardo.", "Leonardo")]
    [InlineData("  Leonardo  ", "Leonardo")]
    [InlineData("\"Leonardo\",", "Leonardo")]
    [InlineData("Leonardo  Chiariglione!", "Leonardo Chiariglione")]
    [InlineData("Anne-Marie", "Anne-Marie")]
    [InlineData("O'Neil.", "O'Neil")]
    [InlineData("Zoë…", "Zoë")]
    [InlineData("...", "")]
    [InlineData("", "")]
    public void TheNameWithoutThePunctuationAroundIt(string typed, string name) => Assert.Equal(name, SubjectGallery.NameOf(typed));

    [Fact]
    public void TheSameNameTypedTwiceIsOneSubject()
    {
        var gallery = new SubjectGallery();
        gallery.EnrolEmbeddings("Leonardo.", face: [1f, 0f]);
        gallery.EnrolEmbeddings("Leonardo", voice: [0f, 1f]);
        Assert.Equal(["Leonardo"], gallery.SubjectIds);
        Assert.True(gallery.HasFace("Leonardo.") && gallery.HasVoice("Leonardo"));
    }
}
