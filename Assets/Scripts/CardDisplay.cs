using UnityEngine;

public class CardDisplay : MonoBehaviour
{
    public Sprite artwork;
    void Start()
    {
        GetComponent<SpriteRenderer>().sprite = artwork;
    }
}
