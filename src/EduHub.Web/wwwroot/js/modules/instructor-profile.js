(() => {
  const form = document.getElementById('instructor-profile-form'); if (!form) return;
  const field = name => form.elements.namedItem(name);
  const text = (id,value) => { document.getElementById(id).textContent=value; };
  const avatars = [...document.querySelectorAll('.eh-mp [data-avatar]')];
  const saved = avatars[0]?.querySelector('img')?.getAttribute('src');
  let objectUrl;
  function render() {
    const name=field('DisplayName').value.trim();
    text('preview-name',name); text('preview-title',field('Title').value); text('preview-bio',field('Bio').value);
    const initials=name.split(/\s+/).filter(Boolean).slice(0,2).map(x=>x[0].toUpperCase()).join('')||'U';
    for(const avatar of avatars) avatar.querySelector('span').textContent=initials;
    const skills=document.getElementById('preview-skills'); skills.replaceChildren();
    for(const skill of field('Expertise').value.split(',').map(x=>x.trim()).filter(Boolean)) {const tag=document.createElement('span');tag.className='eh-mp-skill';tag.textContent=skill;skills.append(tag);}
    const links=document.getElementById('preview-links');links.replaceChildren();
    for(const label of ['Website','LinkedIn','GitHub']) {try{const url=new URL(field(label).value);if(url.protocol!=='https:'||url.username||url.password)continue;const a=document.createElement('a');a.textContent=label;a.href=url.href;a.target='_blank';a.rel='noopener noreferrer';links.append(a);}catch{}}
  }
  function photo() {
    if(objectUrl){URL.revokeObjectURL(objectUrl);objectUrl=undefined;}
    const input=field('Picture'), remove=form.querySelector('#RemovePicture'), file=input.files[0];
    let error='';if(file && (!/\.(jpe?g|png)$/i.test(file.name)||file.size>2*1024*1024||file.size===0)){error='Choose a JPG or PNG no larger than 2 MB.';input.value='';}
    text('picture-error',error);
    if(input.files[0]){objectUrl=URL.createObjectURL(input.files[0]);if(remove)remove.checked=false;}
    const src=remove?.checked?null:objectUrl||saved;
    for(const avatar of avatars){avatar.querySelector('img')?.remove();if(src){const image=document.createElement('img');image.alt='';image.src=src;avatar.append(image);}}
  }
  form.addEventListener('input',render);
  field('Picture').addEventListener('change',photo);
  form.querySelector('#RemovePicture')?.addEventListener('change',()=>{if(form.querySelector('#RemovePicture').checked)field('Picture').value='';photo();});
  render();
})();
