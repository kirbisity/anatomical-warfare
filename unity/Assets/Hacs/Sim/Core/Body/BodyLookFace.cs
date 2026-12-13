using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Body
{
    /// <summary>A made face (HrplFaceRecords.CustomPhotoCast reads it), as plain JS data. It is not a key of the look: BoutEntry.Face holds it, World.MadeFaces carries it to the frame record.</summary>
    public sealed partial class BodyLook
    {
        /// <summary>A made face's object as the look holds it: a plain object of numbers, text and bools (anything else in it is thrown).</summary>
        public static OrderedMap<string, JsValue> ReadMade(DataNode node)
        {
            var map = new OrderedMap<string, JsValue>(true);
            foreach (var m in node.Members) // js-for-of
            {
                DataNode v = m.Value;
                if (v.IsNumber) map[m.Key] = JsValue.Of(v.Number());
                else if (v.IsString) map[m.Key] = JsValue.Of(v.Text());
                else if (v.IsBool) map[m.Key] = JsValue.Of(v.Bool());
                else if (v.IsNull) map[m.Key] = JsValue.Null;
                else throw new System.FormatException(v.Path + ": a made face holds numbers, text and flags only");
            }
            return map;
        }
    }
}
